using Frontier.Battle;
using Frontier.Combat;
using Frontier.Combat.Skill;
using Frontier.Entities.Ai;
using Frontier.Registries;
using Frontier.Sequences;
using Frontier.Sound;
using Frontier.Stage;
using Frontier.UI;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Entities
{
    public class BattleLogicBase : MonoBehaviour
    {
        [Inject] protected BattleRoutinePresenter _presenter    = null;
        [Inject] protected HierarchyBuilderBase _hierarchyBld   = null;
        [Inject] protected StageController _stageCtrl           = null;
        [Inject] private PrefabRegistry _prefabReg              = null;
        [Inject] private SequenceFacade _sequenceFcd            = null;
        [Inject] private SoundEffectPlayer _sePlayer            = null;

        protected bool _isPrevMoving                                        = false;
        private bool _isWalking                                             = false;                // StartWalkによって歩行を指示されているか
        private float _walkSpeedRate                                        = 1.0f;                 // 歩行を指示された際の移動速度の倍率
        protected int[] _tileCostTable                                      = null;                 // タイル移動時のコストテーブル(並列計算する可能性があるため、キャラ毎に保持)
        protected ReadOnlyReference<Character> _readOnlyOwner               = null;
protected Character _opponent                                       = null;
        protected ActionRangeController _actionRangeCtrl                    = null;                 // 行動範囲管理クラス
        protected BaseAi _baseAi                                            = null;                 // AllyもAIに行動を任せる場合があるため、Characterに持たせる
        protected Dictionary<ActiveSkillID, SkillNotifierBase> _reactiveNotifiers = new Dictionary<ActiveSkillID, SkillNotifierBase>();  // リアクション型スキルの通知(装備しているスキルのうち該当するものだけ格納)
        protected ThinkingType _thikType                                    = ThinkingType.BASE;    // 思考タイプ
        protected PARRY_PHASE _parryPhase                                   = PARRY_PHASE.NONE;
        protected ParameterWindowType _paramWinType;
        private ICombatAnimationSequence _combatAnimSeq                     = null;
        private readonly List<Character> _attackTargets                     = new List<Character>();    // 攻撃アニメーションのイベントでダメージを与える対象

        /// <summary>
        /// 攻撃アニメーションのイベント等で、設定済みの攻撃対象へ攻撃を与えた際(HitAttackTargets)に、与えた命中の数(対象の数)を通知します。
        /// スキルによる攻撃が、最初の命中を与えたかの判定に用います(SkillActionBase.HasDealtFirstHit)
        /// </summary>
        public event Action<int> OnAttackTargetsHit;
        private Func<Character, int> _getAttackHpChange                     = null;                 // 攻撃対象のHPの変動量(1回分)を取得する処理
        private float _attackDamageDisplayTime                              = -1f;                  // 攻撃対象へのダメージ表示の時間(秒。負の値の場合は自動で非表示にしない)
        private List<COMMAND_TAG> _executableCommands                       = new List<COMMAND_TAG>();
        private Func<ICombatAnimationSequence>[] _animSeqfactories;
        private GameObject _buffCircle;
        private GameObject _buffAura;

        public bool IsDeclaredDead { get; set; } = false;                           // 死亡確定フラグ(攻撃シーケンスにおいて使用)
        public int[] TileCostTable => _tileCostTable;                               // タイル移動コストテーブルの取得
        public ICombatAnimationSequence CombatAnimSeq => _combatAnimSeq;
		public BaseAi GetAi() => _baseAi;                                           // AIの取得
        public Character GetOpponent() => _opponent;
        /// <summary>
        /// 最後にこのキャラクターへダメージを与えたキャラクターの陣営とレベル(倒れた場合は、倒した相手を表します)。
        /// 連携攻撃の場合、レベルはこのキャラクターを攻撃対象として登録した全キャラクターの平均です。
        /// 罠のように、ダメージを与えた時点で相手が既に破棄されている場合があるため、キャラクターの参照では保持しません
        /// </summary>
        public ( CHARACTER_TAG Tag, float Level ) LastAttacker { get; private set; } = ( CHARACTER_TAG.NONE, 0 );
        /// <summary>
        /// 倒れたことが確定しているか。連携攻撃の途中(後続のヒットが予定されている間)は、HPが0以下であっても確定しません
        /// </summary>
        public bool IsDefeated => _readOnlyOwner.Value.GetStatusRef.IsDead() && _readOnlyOwner.Value.BattleParams.TmpParam.RemainingCooperativeHits <= 0;
        /// <summary>
        /// 指定の変動量の攻撃を1回受けた場合に、倒れたことが確定するかを予測します(IsDefeatedと同じ条件で判定します)。
        /// 連携攻撃の途中で、この1回の後にも後続のヒットが予定されている場合は、HPが0以下になっても確定しません
        /// </summary>
        /// <param name="hpChange">受ける攻撃によるHPの変動量</param>
        public bool WouldBeDefeatedBy( int hpChange )
        {
            var owner = _readOnlyOwner.Value;
            // 受けた際に残りヒット数を1消費するため(TemporaryParameter.RecordCooperativeHit)、残りが1以下であればこの1回が最後となる
            return ( owner.GetStatusRef.CurHP + hpChange ) <= 0 && owner.BattleParams.TmpParam.RemainingCooperativeHits <= 1;
        }
        public ActionRangeController ActionRangeCtrl => _actionRangeCtrl;           // 行動範囲管理クラスの取得
        /// <summary>
        /// 指定スキルのリアクション通知処理を取得します。装備していない、またはリアクション型でないスキルの場合はnullを返します
        /// </summary>
        public T GetSkillNotifier<T>( ActiveSkillID skillID ) where T : SkillNotifierBase
        {
            return _reactiveNotifiers.TryGetValue( skillID, out var notifier ) ? notifier as T : null;
        }

        private delegate bool IsExecutableCommand( Character character, StageController stageCtrl );

        // コマンドメニューに並べるコマンドの実行可否の判定(COMMAND_TAGの値で引く)。
        // 移動はコマンドメニューからではなく、タイル選択での決定から直接行うため、メニューには並べない(null)
        static private IsExecutableCommand[] _executableCommandTables =
        {
            null,
            Command.IsExecutableAttackCommand,
            Command.IsExecutableSkillCommand,
            Command.IsExecutableWaitCommand,
        };

        // 各勢力における敵対勢力(攻撃可能)キャラクタータグ
        static public Func<CHARACTER_TAG, bool>[] IsOpponentFaction = new Func<CHARACTER_TAG, bool>[( int ) CHARACTER_TAG.NUM]
        {
            tag => (tag == CHARACTER_TAG.ENEMY || tag == CHARACTER_TAG.OTHER),  // ALLYにおける攻撃可能勢力
            tag => (tag == CHARACTER_TAG.ALLY || tag == CHARACTER_TAG.OTHER),   // ENEMYにおける攻撃可能勢力
            tag => (tag == CHARACTER_TAG.ALLY || tag == CHARACTER_TAG.ENEMY),   // OTHERにおける攻撃可能勢力
        };

        // 各勢力における自軍(回復・サポート等の対象となる)キャラクタータグ
        static public Func<CHARACTER_TAG, bool>[] IsOwnSideFaction = new Func<CHARACTER_TAG, bool>[( int ) CHARACTER_TAG.NUM]
        {
            tag => (tag == CHARACTER_TAG.ALLY),     // ALLYにおける自軍
            tag => (tag == CHARACTER_TAG.ENEMY),    // ENEMYにおける自軍
            tag => (tag == CHARACTER_TAG.OTHER),    // OTHERにおける自軍
        };

        /// <summary>
        /// 指定の勢力のキャラクターから見て、対象とする勢力に該当するかを判定する処理を取得します。
        /// MEMO : 範囲の計算でタイル毎に呼ばれるため、呼び出しの度にデリゲートを生成しないよう、静的なテーブルの要素を返します
        /// </summary>
        /// <param name="targetFaction">対象とする勢力</param>
        /// <param name="ownerTag">判定の基準となるキャラクターの勢力</param>
        static public Func<CHARACTER_TAG, bool> GetTargetFactionPredicate( TargetFaction targetFaction, CHARACTER_TAG ownerTag )
        {
            return ( TargetFaction.OWN_SIDE == targetFaction ) ? IsOwnSideFaction[( int ) ownerTag] : IsOpponentFaction[( int ) ownerTag];
        }

        /// <summary>
        /// 戦闘ロジックを更新します。BattleRoutineControllerから、フェーズ(各ステート)の更新の後に毎フレーム明示的に呼び出されます。
        /// MEMO : UnityのMonoBehaviour.Update()には依らず、戦闘の管理側から呼び出す形としています。
        ///        「ステートが目的地等を決める → キャラクターが歩く → タイル情報を更新する」という順序を保証するためと、
        ///        個々のステートの更新が(確認ダイアログの表示等で)止まっている間も、歩いているキャラクターが目的のタイルで止まれるようにするためです。
        /// </summary>
        virtual public void UpdateLogic()
        {
            UpdateActionEndState();
            UpdateWalk();
        }

        /// <summary>
        /// 設定済みの移動経路(MovePathHandlerの経路)に沿って歩き始めるよう指示します。
        /// 以降はUpdateLogicによって毎フレーム歩行が進むため、呼び出し側はIsWalkArrivedで到着を確認してください。
        /// </summary>
        /// <param name="moveSpeedRate">移動速度の倍率</param>
        public void StartWalk( float moveSpeedRate = 1.0f )
        {
            _isWalking      = true;
            _walkSpeedRate  = moveSpeedRate;
        }

        /// <summary>
        /// StartWalkによる歩行の指示を解除します(到着を確認した後に呼び出してください)
        /// </summary>
        public void StopWalk()
        {
            _isWalking = false;
        }

        /// <summary>
        /// 設定済みの移動経路の終点に到着しているかを取得します
        /// </summary>
        public bool IsWalkArrived => _actionRangeCtrl.MovePathHdlr.IsEndPathTrace();

        /// <summary>
        /// 歩行を更新します。味方は移動操作(PlayerMoveOperation)による歩行を行うため、AllyBattleLogicでoverrideしています。
        /// </summary>
        virtual protected void UpdateWalk()
        {
            if( _isWalking ) { UpdateMovePath( _walkSpeedRate ); }
        }

        /// <summary>
        /// 行動終了判定を更新します。
        /// 敵・その他キャラクターはAIが「攻撃対象なし」等の理由でATTACK/SKILLを移動前に済み扱いにすることがあるため、
        /// 既定では移動(MOVE)も完了して初めて行動終了とみなします。
        /// 味方は移動の有無を問わず攻撃・スキル実行時点で行動終了とみなすため、AllyBattleLogicでoverrideしています。
        /// </summary>
        protected virtual void UpdateActionEndState()
        {
            var endCommand = _readOnlyOwner.Value.BattleParams.TmpParam.IsEndCommand;
            if( endCommand[( int ) COMMAND_TAG.MOVE] &&
                ( endCommand[( int ) COMMAND_TAG.ATTACK] || endCommand[( int ) COMMAND_TAG.SKILL] ) )
            {
                // 移動後に攻撃またはスキル実行済み → グレー化して行動不可
                BeImpossibleAction();
            }
            else if( endCommand[( int ) COMMAND_TAG.MOVE] && _readOnlyOwner.Value.BattleParams.TmpParam.IsSkillQueued )
            {
                // 移動後にスキルをキュー積み済み → グレー化せず待機フラグのみ立てて行動不可
                _readOnlyOwner.Value.BattleParams.TmpParam.SetEndCommandStatus( COMMAND_TAG.WAIT, true );
            }
        }

        virtual public void Dispose()
        {
            _actionRangeCtrl.Dispose();
        }

        public void Regist( Character owner )
        {
            _readOnlyOwner = new ReadOnlyReference<Character>( owner );
        }

        /// <summary>
        /// キャラクターの位置を設定します
        /// </summary>
        /// <param name="gridIndex">マップグリッドのインデックス</param>
        /// <param name="dir">キャラクター角度</param>
        public void SetPositionOnStage( int tileIndex, in Quaternion dir )
        {
            _readOnlyOwner.Value.BattleParams.TmpParam.CurrentTileIndex = tileIndex;
            _readOnlyOwner.Value.SetPosition( _stageCtrl.GetTileStaticData( tileIndex ).CharaStandPos );
            _readOnlyOwner.Value.SetRotation( dir );
        }

        /// <summary>
        /// 実行可能なコマンドを抽出します
        /// </summary>
        /// <param name="executableCommands">抽出先の引き数</param>
        public void FetchExecutableCommand( out List<COMMAND_TAG> executableCommands, in StageController stageCtrl )
        {
            _executableCommands.Clear();

            for( int i = 0; i < ( int ) COMMAND_TAG.NUM; ++i )
            {
                if( null == _executableCommandTables[i] || !_executableCommandTables[i]( _readOnlyOwner.Value, stageCtrl ) ) continue;

                _executableCommands.Add( ( COMMAND_TAG ) i );
            }

            executableCommands = _executableCommands;
        }

        public bool RegistSelfBuffSequences()
        {
            // 自己バフスキルが使用されている場合にはバフシーケンスを開始(必ず攻撃シーケンスより先に登録する)
            List<ActiveSkillID> skillIDs;
            if( IsUsingSelfBuffSkills( out skillIDs ) )
            {
                foreach( var skillID in skillIDs )
                {
                    _sequenceFcd.RegistSelfBuffs( _readOnlyOwner.Value, skillID );
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// 指定の相手への通常攻撃(通常攻撃の動作を用いるスキルを含む)が、弾を撃つ遠隔攻撃となるかを判定します。
        /// 弾を持つキャラクターでも、相手がStatus.MeleeAttackMaxRange以内にいる場合は近接攻撃となります
        /// </summary>
        /// <param name="target">攻撃する相手</param>
        /// <returns>true : 遠隔攻撃, false : 近接攻撃</returns>
        public bool IsRangedAttackTo( Character target )
        {
            var owner = _readOnlyOwner.Value;
            if( owner.GetBullet() == null ) { return false; }

            return owner.GetStatusRef.MeleeAttackMaxRange < _stageCtrl.CalculateTotalRange( owner.BattleParams.TmpParam.CurrentTileIndex, target.BattleParams.TmpParam.CurrentTileIndex );
        }

        public void RegisterCombatAnimation( COMBAT_ANIMATION_TYPE type )
        {
            _combatAnimSeq = _animSeqfactories[( int ) type]();

            if( _combatAnimSeq != null )
            {
                _combatAnimSeq.Init( _readOnlyOwner.Value );
            }
        }

        /// <summary>
        /// 自身の保留中のスキルゲージ消費量(TmpParam.SkillGaugeConsumption)を消費します
        /// </summary>
        public void ConsumeSkillGauge()
        {
            ConsumeSkillGauge( _readOnlyOwner.Value.BattleParams.TmpParam.SkillGaugeConsumption );
        }

        /// <summary>
        /// 連携としてスキルを実行する際の上乗せ分(CooperativeSkillRules.GetSurcharge)のスキルゲージを消費します。
        /// スキル本来のコストの消費(ConsumeSkillGaugeForSkill)の後に呼び出してください。
        /// </summary>
        public void ConsumeCooperativeSurcharge()
        {
            ref var status = ref _readOnlyOwner.Value.GetStatusRef;
            int surcharge  = CooperativeSkillRules.GetSurcharge();
            Debug.Assert( surcharge <= status.CurSkillGauge, "連携の上乗せ分のスキルゲージが不足しています。選択時の判定(CanAffordCooperativeSurcharge)を確認してください。" );

            status.CurSkillGauge = Mathf.Max( 0, status.CurSkillGauge - surcharge );
        }

        /// <summary>
        /// 指定した量のスキルゲージを消費させ、ゲージのUIの表示を更新します。
        /// 予約データ等、TmpParam.SkillGaugeConsumptionとは別に既に確定している消費量を反映したい場合は、
        /// 直接この引数ありのオーバーロードを使用してください。
        /// </summary>
        public void ConsumeSkillGauge( int amount )
        {
            _readOnlyOwner.Value.GetStatusRef.CurSkillGauge -= amount;
            _readOnlyOwner.Value.BattleParams.TmpParam.SkillGaugeConsumption = 0;

            _presenter.StopAllSkillBoxFlick( _paramWinType );
        }

        /// <summary>
        /// スキルによるスキルゲージの消費を反映し、ゲージのUIの表示を更新します
        /// </summary>
        public void ConsumeSkillGaugeForSkill()
        {
            Character owner = _readOnlyOwner.Value;

            owner.GetStatusRef.CurSkillGauge -= _readOnlyOwner.Value.BattleParams.TmpParam.SkillGaugeConsumption;
            owner.BattleParams.TmpParam.SkillGaugeConsumption = 0;

            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                if( owner.BattleParams.TmpParam.IsSkillsToggledON[i] )
                {
                    owner.BattleParams.TmpParam.IsSkillsUsed[i]      = true;
                    owner.BattleParams.TmpParam.IsSkillsToggledON[i] = false;

                    // 他のキャラクターを表示しているウィンドウには反映しない(複数の対象が同時に防御スキルを使用する場合等)
                    var paramView = _presenter.CharaParamView( _paramWinType );
                    if( !paramView.IsShowing( owner ) ) { continue; }

                    paramView.RefreshParamRender( owner, owner.GetStatusRef, owner.BattleParams.ModifiedParam );
                    paramView.SetSkillBoxToUsing( i );
                }
            }
        }

        /// <summary>
        /// 行動再開時に行動可能状態にします
        /// キャラクターのモデルの色を元に戻す処理も含めます
        /// </summary>
        public void BePossibleAction()
        {
            _readOnlyOwner.Value.BattleParams.TmpParam.Reset();
            // スキルの使用フラグをリセットする以上、適用済みのスキル効果も併せて取り除く
            // (自己バフスキルを使用したまま戦闘せずに行動を終えた場合などに、効果が残り続けないようにするため)
            _readOnlyOwner.Value.BattleParams.ResetAppliedSkills( _readOnlyOwner.Value.GetStatusRef );
            _readOnlyOwner.Value.RefreshUseableSkillFlags( SituationType.NONE );
            _readOnlyOwner.Value.RestoreMaterialsOriginalColor();
        }

        /// <summary>
        /// 行動終了時など、行動不可の状態にします
        /// キャラクターモデルの色を変更し、行動不可であることを示す処理も含めます
        /// </summary>
        public void BeImpossibleAction()
        {
            for( int i = 0; i < ( int ) COMMAND_TAG.NUM; ++i )
            {
                _readOnlyOwner.Value.BattleParams.TmpParam.SetEndCommandStatus( ( COMMAND_TAG ) i, true );
            }

            // 行動終了を示すためにマテリアルの色味をグレーに変更
            _readOnlyOwner.Value.SetMaterialsGrayColor();
        }

        /// <summary>
        /// タイルの移動コストテーブルを適用します
        /// </summary>
        /// <param name="costTable"></param>
        public void ApplyCostTable( int[] costTable )
        {
            _tileCostTable = costTable;
        }

        public bool IsEquipSkillToggledOn( int skillIdx )
        {
            if( skillIdx < 0 || EQUIPABLE_ACTIVE_SKILL_MAX_NUM <= skillIdx )
            {
                Debug.Assert( false, "指定されているスキルの装備インデックス値がスキルの装備範囲を超えています。" );
                return false;
            }

            return _readOnlyOwner.Value.BattleParams.TmpParam.IsSkillsToggledON[skillIdx];
        }

        public bool IsUsingEquipSkill( int skillIdx )
        {
            if( skillIdx < 0 || EQUIPABLE_ACTIVE_SKILL_MAX_NUM <= skillIdx )
            {
                Debug.Assert( false, "指定されているスキルの装備インデックス値がスキルの装備範囲を超えています。" );
                return false;
            }

            return _readOnlyOwner.Value.BattleParams.TmpParam.IsSkillsUsed[skillIdx];
        }

        public bool IsUsingSelfBuffSkills( out List<ActiveSkillID> skillIDs )
        {
            skillIDs = new List<ActiveSkillID>();

            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                if( !IsUsingEquipSkill( i ) ) { continue; }

                var skillID = _readOnlyOwner.Value.GetEquipSkillID( i );
                var skillData = ActiveSkillsData.data[( int ) skillID];
                if( skillData.ActionType == ActionType.BUFF && ActiveSkillsData.IsCombatModifierSkill( skillID ) )
                {
                    skillIDs.Add( skillID );

                    return true;
                }
            }

            return false;
        }

        public bool IsSkillToggledTransitActionState( out int equipIndex )
        {
            equipIndex = -1;

            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                if( IsEquipSkillToggledOn( i ) )
                {
                    ActiveSkillID skillID = _readOnlyOwner.Value.GetEquipSkillID( i );
                    if( ActiveSkillsData.IsTransitionSkill( skillID ) )
                    {
                        equipIndex = i;

                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 指定のスキルが使用登録されているかを判定します
        /// 使用登録されている場合は、そのスキルの装備インデックス値を返します
        /// </summary>
        /// <param name="skillID">指定スキルID</param>
        /// <returns>使用登録されているか否か</returns>
        public int GetUsingSkillSlotIndexById( ActiveSkillID skillID )
        {
            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                if( !IsUsingEquipSkill( i ) ) { continue; }

                if( _readOnlyOwner.Value.GetEquipSkillID( i ) == skillID ) { return i; }
            }

            return -1;
        }

        /// <summary>
        /// 対戦相手を設定します(攻撃アニメーションの攻撃対象も、対戦相手のみとなります)
        /// </summary>
        /// <param name="opponent">対戦相手</param>
        public void SetOpponentCharacter( Character opponent )
        {
            _opponent = opponent;
            // カウンター等で予測変動量が設定し直されるため、当たった時点の値を用いる
            SetAttackTargets( new[] { opponent }, target => target.BattleParams.TmpParam.ExpectedHpChange );
        }

        /// <summary>
        /// 攻撃アニメーションのイベントでダメージを与える対象を設定します。
        /// 対戦相手は1対1の攻撃(通常攻撃)でのみ設定されるため、対象が複数となり得るスキルではこちらを使用してください。
        /// 設定はシーケンスの終了時(ResetOnEndOfAttackSequence)に解除されます
        /// </summary>
        /// <param name="targets">攻撃対象</param>
        /// <param name="getHpChange">攻撃対象のHPの変動量(1回分)を取得する処理。攻撃が当たる度に呼び出します</param>
        /// <param name="damageDisplayTime">ダメージ表示の時間(秒)。負の値の場合は自動で非表示にしません</param>
        public void SetAttackTargets( IEnumerable<Character> targets, Func<Character, int> getHpChange, float damageDisplayTime = -1f )
        {
            _attackTargets.Clear();
            _attackTargets.AddRange( targets );
            _getAttackHpChange       = getHpChange;
            _attackDamageDisplayTime = damageDisplayTime;
        }

        /// <summary>
        /// 設定済みの攻撃(SetAttackTargets)を次に1回当てた場合に、指定の対象が倒れたことが確定するかを予測します。
        /// 遠隔攻撃の複数回攻撃において、弾が当たる前に次の攻撃へ移るかを判定するために用います
        /// </summary>
        /// <param name="target">攻撃対象</param>
        public bool WillDefeatByNextHit( Character target )
        {
            if( null == target || null == _getAttackHpChange ) { return false; }

            return target.BattleLogic.WouldBeDefeatedBy( _getAttackHpChange( target ) );
        }

        /// <summary>
        /// 設定済みの攻撃対象全員に、1回分の攻撃を与えます
        /// </summary>
        /// <returns>攻撃対象が設定されていたか</returns>
        public bool HitAttackTargets()
        {
            foreach( var target in _attackTargets )
            {
                target.BattleLogic.ReceiveAttackHit( _readOnlyOwner.Value, _getAttackHpChange( target ), _attackDamageDisplayTime, _readOnlyOwner.Value.AttackHitSe );
            }

            if( 0 < _attackTargets.Count ) { OnAttackTargetsHit?.Invoke( _attackTargets.Count ); }

            return 0 < _attackTargets.Count;
        }

        /// <summary>
        /// 1回分の攻撃を受けます。変動量をHPへ反映し、死亡・被弾モーションと命中の効果音の再生、ダメージの表示を行います。
        /// 通常攻撃・スキルを問わず、攻撃によるダメージは全てここで処理します
        /// </summary>
        /// <param name="attacker">攻撃したキャラクター</param>
        /// <param name="hpChange">HPの変動量</param>
        /// <param name="damageDisplayTime">ダメージ表示の時間(秒)。負の値の場合は自動で非表示にしません</param>
        /// <param name="hitSe">命中の効果音(nullの場合は再生しません)。ダメージを与えられなかった場合は、代わりに攻撃を弾く共通の音を再生します</param>
        public void ReceiveAttackHit( Character attacker, int hpChange, float damageDisplayTime, SoundEffectData hitSe )
        {
            // 既に倒れている場合は何もしない
            // MEMO : 倒れたキャラクターの実体は、シーケンスが完全に終了するまで破棄されない(BattleCharacterCoordinator.DisposePendingDeadCharacters参照)
            if( IsDefeated ) { return; }

            var owner = _readOnlyOwner.Value;

            owner.GetStatusRef.CurHP += hpChange;
            bool isCooperativeHit = owner.BattleParams.TmpParam.RecordCooperativeHit( hpChange );
            RecordAttacker( attacker.GetStatusRef.characterTag, isCooperativeHit ? owner.BattleParams.TmpParam.CooperativeAttackerLevel : attacker.GetStatusRef.Level );

            if( IsDefeated )
            {
                BeDefeated();
            }
            // HPが減らない場合と、ガードスキルの使用中は、被弾モーションを再生しない
            else if( hpChange < 0 && GetUsingSkillSlotIndexById( ActiveSkillID.GUARD ) < 0 )
            {
                owner.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.GET_HIT );
            }

            // ダメージを与えられなかった場合("No Damage"と表示される場合)は、攻撃の種別によらず、攻撃を弾く共通の音を鳴らす
            _sePlayer.Play( ( hpChange == 0 ) ? _prefabReg.NoDamageSe : hitSe );
            // 連携攻撃の命中は、立て続けに当たる他の命中の表記と重ならないよう、連携攻撃用の表記で表示する
            if( isCooperativeHit )  { _presenter.ShowCooperativeDamageOnCharacter( owner, hpChange, damageDisplayTime ); }
            else                    { _presenter.ShowDamageOnCharacter( owner, hpChange, damageDisplayTime ); }
        }

        /// <summary>
        /// ダメージを与えたキャラクターを記録します。攻撃以外(罠等)でダメージを与える場合に、HPを減らす前に呼び出してください
        /// </summary>
        /// <param name="tag">ダメージを与えたキャラクターの陣営</param>
        /// <param name="level">ダメージを与えたキャラクターのレベル(連携攻撃の場合は平均)</param>
        public void RecordAttacker( CHARACTER_TAG tag, float level )
        {
            LastAttacker = ( tag, level );
        }

        /// <summary>
        /// 連携攻撃で予定されていたヒットが残ったまま(倒れたことが確定しないまま)、HPが0以下となっている場合に、倒れたことを確定させます。
        /// 予定していたヒット数と実際に与えたヒット数が食い違った場合に、HPが0のまま生き残ることを防ぐため、連携攻撃の終了時に呼び出してください
        /// </summary>
        /// <returns>倒れたことを確定させたか(既に確定している場合や、HPが残っている場合はfalse)</returns>
        public bool ConfirmPendingDefeat()
        {
            var owner = _readOnlyOwner.Value;
            if( !owner.GetStatusRef.IsDead() || owner.BattleParams.TmpParam.RemainingCooperativeHits <= 0 ) { return false; }

            Debug.LogWarning( $"連携攻撃で予定されていたヒットが{owner.BattleParams.TmpParam.RemainingCooperativeHits}回残ったまま終了したため、{owner.name}が倒れたことを確定させます。" );

            owner.BattleParams.TmpParam.SetRemainingCooperativeHits( 0 );
            BeDefeated();

            return true;
        }

        /// <summary>
        /// 倒れたことが確定した際の処理として、HPを0にそろえ、死亡モーションを再生します
        /// (死亡の通知は、死亡モーションのイベントから行われます。BattleAnimationEventReceiver.DieOnAnimEvent参照)
        /// </summary>
        private void BeDefeated()
        {
            var owner = _readOnlyOwner.Value;
            owner.GetStatusRef.CurHP = 0;
            owner.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.DIE );
        }

        /// <summary>
        /// ガードスキルを使用している場合、ガードモーションの開始・終了を切り替えます(使用していない場合は何もしません)
        /// </summary>
        /// <param name="isGuard">ガードモーションを開始するか</param>
        public void SetGuardMotion( bool isGuard )
        {
            if( GetUsingSkillSlotIndexById( ActiveSkillID.GUARD ) < 0 ) { return; }

            _readOnlyOwner.Value.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.GUARD, isGuard );
        }

        /// <summary>
        /// 攻撃を受ける際の設定を行います
        /// </summary>
        public void SetReceiveAttackSetting() { }

        public void ResetUseSkills()
        {
            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                _readOnlyOwner.Value.BattleParams.TmpParam.IsSkillsUsed[i] = false;
            }
        }

        /// <summary>
        /// 対戦相手の設定をリセットします
        /// </summary>
        public void ResetOnEndOfAttackSequence()
        {
            var owner = _readOnlyOwner.Value;

            _opponent = null;   // 対戦相手情報をリセット
            _attackTargets.Clear();
            _getAttackHpChange = null;
            // 連携攻撃で予定されていたヒットが残っていても、次の戦闘へは持ち越さない(受けた命中の合計も同様)
            owner.BattleParams.TmpParam.ClearCooperativeHits();
            ResetUseSkills();   // 使用スキル情報をリセット

            // 使用ONのまま攻撃を受けたスキル(防御時のGUARD等)のフラグもリセットする
            // (ONのまま残ると、次の戦闘で再度切り替えた際に効果の重複適用や、ゲージ消費量の不整合が生じるため)
            owner.BattleParams.TmpParam.ResetSkillsToggledOn();
            // スキルの効果(防御力・攻撃力の倍率、攻撃回数)は戦闘1回限りのため、ここで取り除く
            owner.BattleParams.ResetAppliedSkills( owner.GetStatusRef );
            // スキルの効果を取り除いたため、バフエフェクトも併せて取り除く
            RemoveBuffEffect();
            // 戦闘のために相手の方へ向き直っていても、維持を指示されている向き(攻撃の予兆を示している移動方向等)があれば戻す
            owner.RestoreHeldRotation();
        }

        public void RevertSkillsToggledOn()
        {
            var owner = _readOnlyOwner.Value;

            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                if( owner.BattleParams.TmpParam.IsSkillsToggledON[i] )
                {
                    ToggleEquipSkill( i );
                }
            }

            owner.BattleParams.TmpParam.SkillGaugeConsumption = 0;
        }

        /// <summary>
        /// 強制的に移動を停止させます
        /// </summary>
        public void ForcedStopMoving()
        {
            _isPrevMoving = false;
            _isWalking    = false;
            _actionRangeCtrl.MovePathHdlr.ClearMovePath();
            _readOnlyOwner.Value.ResetVelocityAcceleration();
            _readOnlyOwner.Value.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.MOVE, false );
        }

        virtual public void Setup()
        {
            LazyInject.GetOrCreate( ref _actionRangeCtrl, () => _hierarchyBld.InstantiateWithDiContainer<ActionRangeController>( false ) );
            _reactiveNotifiers.Clear();

            IsDeclaredDead = false;
            _animSeqfactories = new Func<ICombatAnimationSequence>[]
            {
                () => _hierarchyBld.InstantiateWithDiContainer<ClosedAttackAnimationSequence>(false),
                () => _hierarchyBld.InstantiateWithDiContainer<RangedAttackAnimationSequence>(false),
                () => _hierarchyBld.InstantiateWithDiContainer<ParryAnimationSequence>(false),
                () => _hierarchyBld.InstantiateWithDiContainer<InPlaceClosedAttackAnimationSequence>(false)
            };
        }

        virtual public void Init()
        {
            _isPrevMoving = false;
            _isWalking    = false;
            _actionRangeCtrl.Init( _readOnlyOwner.Value );
            _readOnlyOwner.Value.BattleParams.Init();
            // 装備中のパッシブスキルによる常時の補正を、戦闘開始時点から反映しておく
            _readOnlyOwner.Value.BattleParams.RefreshModifiedParam( _readOnlyOwner.Value.GetStatusRef );
            _readOnlyOwner.Value.RefreshUseableSkillFlags( SituationType.NONE );

            InitSkillNotifier();                                // スキルの通知クラスを初期化
            ApplyCostTable( TileCostTables.defaultCostTable );  // タイル移動コストテーブルを初期化
        }

        /// <summary>
        /// キャラクターの思考タイプを設定します
        /// </summary>
        /// <param name="type">設定する思考タイプ</param>
        virtual public void SetThinkType( in ThinkingSetting setting ) { }

        /// <summary>
        /// 戦闘に使用するスキルを選択します
        /// </summary>
        virtual public void SelectUseSkills( SituationType type ) { }

        /// <summary>
        /// 攻撃を受ける際に使用する防御スキルを選択し、使用ONにします(味方は操作で選択するため何もしません)
        /// </summary>
        /// <param name="context">攻撃を受ける状況</param>
        /// <param name="useableScope">その攻撃に対して使用可能なスキルの範囲</param>
        /// <param name="reservedSkillGauge">他の用途のために残しておくスキルゲージの量</param>
        virtual public void SelectDefenceSkills( in DefenceSkillContext context, UseableSkillScope useableScope, int reservedSkillGauge ) { }

        /// <summary>
        /// 攻撃可能範囲の表示・非表示を切り替えます
        /// </summary>
        virtual public void ToggleDisplayDangerRange() { }

        /// <summary>
        /// 攻撃可能範囲の表示・非表示を設定します
        /// </summary>
        /// <param name="isShow"></param>
        virtual public void SetDisplayDangerRange( bool isShow ) { }

        /// <summary>
        /// 指定のスキルの使用設定を切り替えます。
        /// 使用ONにした場合はスキルの効果(攻撃回数・倍率・消費ゲージ等)を適用し、OFFにした場合は取り除きます
        /// </summary>
        /// <param name="index">指定のスキルのインデックス番号</param>
        public void ToggleEquipSkill( int index )
        {
            var owner = _readOnlyOwner.Value;
            bool IsToggledToUse = owner.BattleParams.TmpParam.IsSkillsToggledON[index] = !owner.BattleParams.TmpParam.IsSkillsToggledON[index];

            ActiveSkillID skillID = owner.GetEquipSkillID( index );
            if( !ActiveSkillsData.IsValidSkill( skillID ) ) { return; }

            if( IsToggledToUse )
            {
                owner.BattleParams.ApplySkill( skillID, owner.GetStatusRef );
            }
            else
            {
                owner.BattleParams.RemoveSkill( skillID, owner.GetStatusRef );
            }
        }

        /// <summary>
        /// キャラクターを、作成済みのパスに沿って移動させます
        /// </summary>
        /// <param name="moveSpeedRate">移動速度レート</param>
        /// <returns>移動が終了したか</returns>
        virtual public bool UpdateMovePath( float moveSpeedRate = 1.0f )
        {
            var pathHdlr = _actionRangeCtrl.MovePathHdlr;

            // 移動ルートの最終インデックスに到達している場合は、目標タイルに到達しているため終了
            if( pathHdlr.IsEndPathTrace() ) { return true; }

            bool toggleAnimation = false;
            var focusedTileData = pathHdlr.GetFocusedTileStaticData();
            var focusedTilePos = focusedTileData.CharaStandPos;
            Vector3 prevDirXZ = ( focusedTilePos - _readOnlyOwner.Value.GetPreviousPosition() ).XZ().normalized;
            Vector3 focusDirXZ = ( focusedTilePos - _readOnlyOwner.Value.GetPosition() ).XZ().normalized;
            Action<float, float, Vector3, Vector3> jumpAction = ( float dprtHeight, float destHeight, Vector3 dprtPos, Vector3 destPos ) =>
            {
                // 高低差が一定以上ある場合はジャンプ動作を開始
                if( NEED_JUMP_HEIGHT_DIFFERENCE <= ( int ) Math.Abs( destHeight - dprtHeight ) )
                {
                    _readOnlyOwner.Value.StartTileMoveJump( in dprtPos, in destPos, moveSpeedRate );
                }
            };

            // 現在の目標タイルに到達している場合はインデックス値をインクリメントすることで目標タイルを更新する
            if( Vector3.Dot( prevDirXZ, focusDirXZ ) <= 0 )
            {
                _readOnlyOwner.Value.SetPosition( focusedTilePos );   // 位置を目標タイルに合わせる
                _readOnlyOwner.Value.ResetVelocityAcceleration();     // 速度、加速度をリセット
                _readOnlyOwner.Value.BattleParams.TmpParam.CurrentTileIndex = pathHdlr.GetFocusedWaypointIndex();    // キャラクターが保持するタイルインデックスを更新
                pathHdlr.IncrementFocusedWaypointIndex();                            // 目標インデックス値をインクリメントして次の目標タイルに更新

                // 最終インデックスに到達している場合は移動アニメーションを停止して終了
                if( pathHdlr.IsEndPathTrace() )
                {
                    if( _isPrevMoving ) { toggleAnimation = true; }

                    _isPrevMoving = false;
                }
                // まだ移動が続く場合は次の目標タイルを目指して速度と向きを設定
                else
                {
                    var nextTileData = pathHdlr.GetFocusedTileStaticData();
                    var nextTilePos = nextTileData.CharaStandPos;
                    Vector3 nextDirXZ = ( nextTilePos - _readOnlyOwner.Value.GetPosition() ).XZ().normalized;

                    _readOnlyOwner.Value.SetVelocityAndAcceleration( nextDirXZ * CHARACTER_MOVE_SPEED * moveSpeedRate, Vector3.zero );
                    _readOnlyOwner.Value.SetRotation( Quaternion.LookRotation( nextDirXZ ) );

                    jumpAction( focusedTileData.Height, nextTileData.Height, focusedTilePos, nextTilePos );
                }
            }
            else
            {
                // 移動開始の場合は速度と向きを設定
                if( !_isPrevMoving )
                {
                    var currentTileData = _stageCtrl.GetTileStaticData( _readOnlyOwner.Value.BattleParams.TmpParam.CurrentTileIndex );

                    _readOnlyOwner.Value.SetVelocityAndAcceleration( focusDirXZ * CHARACTER_MOVE_SPEED * moveSpeedRate, Vector3.zero );
                    _readOnlyOwner.Value.SetRotation( Quaternion.LookRotation( focusDirXZ ) );
                    toggleAnimation = true;

                    jumpAction( currentTileData.Height, focusedTileData.Height, currentTileData.CharaStandPos, focusedTilePos );
                }

                _isPrevMoving = true;
            }

            if( toggleAnimation ) { _readOnlyOwner.Value.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.MOVE, _isPrevMoving ); } // 移動アニメーションの切替

            return !_isPrevMoving;
        }

        /// <summary>
        /// 装備しているスキルのうち、リアクション型のもの(パリィ等)のみ通知クラスを初期化します
        /// </summary>
        private void InitSkillNotifier()
        {
            _reactiveNotifiers.Clear();

            for( int i = 0; i < ( int ) EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                ActiveSkillID skillID = _readOnlyOwner.Value.GetEquipSkillID( i );
                if( !ActiveSkillsData.ReactiveSkillNotifierFactory.TryGetValue( skillID, out var factory ) ) { continue; }

                var notifier = factory();
                notifier.Init( _readOnlyOwner.Value );
                _reactiveNotifiers[skillID] = notifier;
            }
        }

        public void AddBuffEffect()
        {
            _buffCircle = _hierarchyBld.CreateGameObject( _prefabReg.BuffCirclePrefab, true, "BuffCircle" );
            _buffAura   = _hierarchyBld.CreateGameObject( _prefabReg.BuffAuraPrefab, true, "BuffAura" );
            _buffCircle.transform.SetParent( _readOnlyOwner.Value.transform, false );
            _buffAura.transform.SetParent( _readOnlyOwner.Value.transform, false );
        }

        public void RemoveBuffEffect()
        {
            Destroy( _buffCircle );
            Destroy( _buffAura );
            _buffCircle = null;
            _buffAura   = null;
        }
    }
}