using Frontier.Combat;
using Frontier.Entities;
using Frontier.Entities.Ai;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 戦闘キャラクターの配置や消去、取得などを行います
    /// </summary>
    public class BattleCharacterCoordinator
    {
        [Inject] private BattleRoutineController _btlRtnCtrl               = null;
        [Inject] private StageController _stgCtrl                          = null;
        [Inject] private SkillActionReservationQueue _reservationQueue     = null;
        [Inject] private Frontier.Entities.Ai.AttackTelegraphRegistry _telegraphRegistry = null;
        [Inject] private GroundworkRegistry _groundworkReg                 = null;
        [Inject] private StatusEffectRegistry _statusEffectReg             = null;
        [Inject] private MoraleHandler _moraleHdlr                         = null;
#if UNITY_EDITOR
        [InjectOptional] private Frontier.DebugTools.DebugSettings _debugSettings = null;
#endif // UNITY_EDITOR

        private CharacterDictionary _characterDict      = null; // キャラクターハッシュテーブル(あくまで戦闘用のインスタンスであるため、DiContainerで定義されているものとは別のインスタンスです)
        
        private CharacterKey _diedCharacterKey;
        private CharacterKey _battleBossCharacterKey;
        private CharacterKey _escortTargetCharacterKey;
        // NotifyCharacterDied() で死亡通知を受けたが、まだ実体(GameObject)を破棄していないキャラクターの一覧。
        // DisposePendingDeadCharacters() でまとめて破棄されるまでの間、シーケンス側からの参照に応え続けられるよう保持する。
        private List<Character> _pendingDisposalCharacters = new List<Character>();
        // この戦闘で倒れた味方のcharacterIndex(UserDomain.Members内の位置)の一覧。部隊から除くために、戦闘の終了まで保持する。
        private List<int> _diedAllyIndices = new List<int>();
        // NotifyCharacterDied() で確定したが、まだ演出・加算を行っていない撃破報酬(アニマ)の一覧。
        // 攻撃・スキルシーケンス実行中は加算せず、DispensePendingAnimaRewards() でシーケンス完全終了直後に
        // まとめて演出付きで放出する(実際の加算は演出がUIへ到達した時点で行われる)。
        private List<( Vector3 position, int amount )> _pendingAnimaRewards = new List<( Vector3, int )>();
        // NotifyCharacterDied() で確定したが、まだ反映していない、撃破による士気の変動の集計。
        // アニマと同様、DispensePendingDefeatMorale() でシーケンス完全終了直後に反映する。
        private DefeatMoraleTally _pendingDefeatMorale = null;
        private bool _isHoldingMoraleEffects = false;   // 士気レベルの効果の反映を保留しているか(連携攻撃中)
        // 待ち構えている(思考タイプがINTERCEPTの)キャラクターの集団管理
        private InterceptGroupRegistry _interceptGroupReg = new InterceptGroupRegistry();

        public InterceptGroupRegistry InterceptGroupReg => _interceptGroupReg;

        public delegate void StageAnim();

        /// <summary>
        /// 初期化します
        /// </summary>
        public void Init()
        {
            _diedCharacterKey           = new CharacterKey( CHARACTER_TAG.NONE, -1 );
            _battleBossCharacterKey     = new CharacterKey( CHARACTER_TAG.NONE, -1 );
            _escortTargetCharacterKey   = new CharacterKey( CHARACTER_TAG.NONE, -1 );
            _pendingDisposalCharacters.Clear();
            _diedAllyIndices.Clear();
            _pendingAnimaRewards.Clear();
            _pendingDefeatMorale = CreateDefeatMoraleTally();
            _interceptGroupReg.Init();

            LazyInject.GetOrCreate( ref _characterDict, () => new CharacterDictionary() );
        }

        /// <summary>
        /// キャラクターを初期位置に配置し、リストとハッシュに登録します。
        /// 通常の戦闘では、味方は配置フェーズでユーザーが配置するためAddAllyToListを使用し、ここでは味方以外を登録します。
        /// 戦闘デバッグのように、味方の配置まで決まったデータから組み立てる場合は、味方もここで登録します
        /// </summary>
        /// <status name="chara">登録対象のキャラクター</status>
        public void AddCharacterToList( Character chara, int initGridIndex, Direction initDir )
        {
            chara.OnBattleEnter( _btlRtnCtrl.GetBtlCameraCtrl );
            PlaceCharacterAtStartPosition( chara, initGridIndex, initDir );
            RegisterCharacter( chara );
        }

        public void AddAllyToList( Character pl )
        {
            pl.OnBattleEnter( _btlRtnCtrl.GetBtlCameraCtrl );
            RegisterCharacter( pl );
        }

        private void RegisterCharacter( Character chara )
        {
            var status = chara.GetStatusRef;
            CharacterKey charaKey = new CharacterKey( status.characterTag, status.characterIndex );
            _characterDict.Add( in charaKey, chara );
            ApplyMoraleEffect( chara );
        }

        /// <summary>
        /// 戦闘に参加している全キャラクターに、所属陣営の現在の士気レベルの効果を反映します(士気の変化時に呼び出します)。
        /// 反映を保留している間(HoldMoraleEffects)は何もしません
        /// </summary>
        public void ApplyMoraleEffects()
        {
            if( _isHoldingMoraleEffects ) { return; }

            foreach( var chara in _characterDict.GetAllCharacters() )
            {
                ApplyMoraleEffect( chara );
            }
        }

        /// <summary>
        /// 士気レベルの効果の反映を保留するか否かを設定します。保留を解除した際に、その時点の士気レベルの効果を反映します。
        /// 連携攻撃中に上昇した士気によって、残りの参加者のダメージが使用前の予測から変わらないようにするために使用します
        /// </summary>
        public void HoldMoraleEffects( bool isHold )
        {
            _isHoldingMoraleEffects = isHold;
            ApplyMoraleEffects();
        }

        /// <summary>
        /// 指定キャラクターに、所属陣営の現在の士気レベルの効果を反映します。士気を持たない陣営(OTHER)の場合は影響を受けません
        /// </summary>
        private void ApplyMoraleEffect( Character chara )
        {
            var tag         = chara.GetStatusRef.characterTag;
            int moraleLevel = _moraleHdlr.HasMorale( tag ) ? _moraleHdlr.GetMoraleLevel( tag ) : MoraleEffectsData.LEVEL_NONE;

            chara.BattleParams.SetMoraleLevel( moraleLevel, chara.GetStatusRef );
        }

        /// <summary>
        /// 該当キャラクターが死亡した際などにリストから対象を削除します
        /// </summary>
        /// <status name="charaKey">削除対象のキャラクター</status>
        public void RemoveCharacterFromList( CharacterKey charaKey )
        {
            var chara = UnregisterCharacter( charaKey );
            chara.BattleParams.SetMoraleLevel( MoraleEffectsData.LEVEL_NONE, chara.GetStatusRef );  // 戦闘から外れるため、士気の影響を取り除く
            chara.OnBattleExit();
        }

        /// <summary>
        /// キャラクターをリストとハッシュから除去します。戦闘からの退出処理(OnBattleExit)は行いません。
        /// </summary>
        /// <param name="charaKey">除去対象のキャラクター</param>
        /// <returns>除去したキャラクター</returns>
        private Character UnregisterCharacter( in CharacterKey charaKey )
        {
            var chara = _characterDict.Get( charaKey );
            NullCheck.AssertNotNull( chara, nameof( chara ) );

            _characterDict.Remove( in charaKey );
            // 待ち構えの集団に所属している場合は、行動開始の判定対象から外す
            if( chara.BattleLogic != null && chara.BattleLogic.GetAi() is AiIntercept interceptAi )
            {
                _interceptGroupReg.Unregister( interceptAi );
            }

            return chara;
        }

        /// <summary>
        /// キャラクターの死亡を通知します。リストからの除去・関連予約の強制終了までを一括で行います。
        /// 各キャラクターの死亡アニメーション完了時(BattleAnimationEventReceiver.DieOnAnimEvent)から呼ばれることを想定しており、
        /// 攻撃の種類(単独攻撃・複数体を巻き込むスキル・連携攻撃など)に関わらず、死亡したキャラクター自身が通知する形になります。
        /// 通知時点ではまだ実体(GameObject)は破棄しません。攻撃・スキルシーケンス側がカメラ演出等で
        /// このキャラクターの参照を使い続けている可能性があるため、破棄待ちリストに積むだけに留め、
        /// 実際の破棄は DisposePendingDeadCharacters() (シーケンス完全終了時) にまとめて行います。
        /// </summary>
        public void NotifyCharacterDied( in CharacterKey characterKey )
        {
            var chara = _characterDict.Get( characterKey );
            if( chara == null ) { return; } // 既に処理済みなどで多重通知になった場合はここで防止

            // 敵を撃破した際のアニマを保留する(この時点ではまだ加算しない)
            if( characterKey.CharacterTag == CHARACTER_TAG.ENEMY )
            {
                int anima = EnemyRewardData.CalcAnima( chara.GetStatusRef );
                if( 0 < anima )
                {
                    // MEMO : chara.transform.positionは攻撃シーケンス演出用にステージ中央付近へ寄せられた
                    // クローズアップ位置(TransitBattleField参照)の場合があり、演出再生時(シーケンス完全終了後、
                    // カメラが通常視点に戻った後)の座標変換には使えない。タイル上の元の立ち位置を使う。
                    Vector3 diedPosition = _stgCtrl.GetTileStaticData( chara.BattleParams.TmpParam.CurrentTileIndex ).CharaStandPos;
                    _pendingAnimaRewards.Add( ( diedPosition, anima ) );
                }
            }

            if( characterKey.CharacterTag == CHARACTER_TAG.ALLY ) { _diedAllyIndices.Add( characterKey.CharacterIndex ); }

            var lastAttacker = chara.BattleLogic.LastAttacker;
            _pendingDefeatMorale.Add( chara, lastAttacker.Tag, lastAttacker.Level );

            SetDiedCharacterKey( characterKey );
            // MEMO : ここでは戦闘からの退出処理(OnBattleExit)を行わず、DisposePendingDeadCharacters()まで遅らせる。
            //        AllyはOnBattleExit()で戦闘ロジック(BattleLogic)を破棄・nullにするため、ここで呼ぶと
            //        攻撃・スキルシーケンスの残り(終了時のResetOnEndOfAttackSequence等)が例外で止まり、
            //        シーケンスが完了せず死亡した味方の実体が破棄されなくなる。
            UnregisterCharacter( characterKey );
            ForceEndExhaustedReservations( characterKey );
            _telegraphRegistry.Remove( chara );    // 撃破されたキャラクターが予約していた攻撃(予兆)を取り消す
            _groundworkReg.RemoveByOwnerDeath( characterKey );
            _statusEffectReg.RemoveByCharacterDeath( characterKey );
            _pendingDisposalCharacters.Add( chara );
        }

        /// <summary>
        /// NotifyCharacterDied() で死亡通知を受けたキャラクターのうち、まだ実体(GameObject)を
        /// 破棄していないものをまとめて破棄します。シーケンス(攻撃・スキル等)が完全に終了したタイミングで
        /// 呼び出すことを想定しており、実体の破棄責任はこのクラスに一本化しています。
        /// </summary>
        public void DisposePendingDeadCharacters()
        {
            if( _pendingDisposalCharacters.Count <= 0 ) { return; }

            foreach( var chara in _pendingDisposalCharacters )
            {
                chara.OnBattleExit();
                chara.Dispose();
            }
            _pendingDisposalCharacters.Clear();
        }

        /// <summary>
        /// NotifyCharacterDied() で保留された撃破報酬(アニマ)を、演出のトリガーとしてまとめて放出します。
        /// DisposePendingDeadCharacters()と同様、シーケンス(攻撃・スキル等)が完全に終了したタイミングで
        /// 呼び出すことを想定しています。実際のアニマ加算は演出側のコールバック(onEachReward)に委ねます。
        /// </summary>
        /// <param name="onEachReward">保留されていた報酬1件毎に呼ばれるコールバック(倒した位置, 獲得量)</param>
        public void DispensePendingAnimaRewards( Action<Vector3, int> onEachReward )
        {
            if( _pendingAnimaRewards.Count <= 0 ) { return; }

            foreach( var reward in _pendingAnimaRewards )
            {
                onEachReward( reward.position, reward.amount );
            }
            _pendingAnimaRewards.Clear();
        }

        /// <summary>
        /// NotifyCharacterDied() で保留された、撃破による士気の変動を反映します。1度の攻撃で複数体が倒れた場合は、合計にその分の増減を加えてまとめて反映します。
        /// 1つの陣営に上昇と低下の両方がある場合(相打ち等)は、差し引きした量を反映します。
        /// DispensePendingAnimaRewards()と同様、シーケンス(攻撃・スキル等)が完全に終了したタイミングで呼び出すことを想定しています
        /// (変動した士気による攻撃力等の変化が、倒した攻撃自身の残りのダメージに影響しないようにするため)。
        /// </summary>
        /// <param name="changeMorale">変動する陣営毎に呼ばれる、士気を増減させるコールバック(陣営, 変動量)</param>
        public void DispensePendingDefeatMorale( Action<CHARACTER_TAG, int> changeMorale )
        {
            int allyChange   = _pendingDefeatMorale.GetChange( CHARACTER_TAG.ALLY );
            int enemyChange  = _pendingDefeatMorale.GetChange( CHARACTER_TAG.ENEMY );
            _pendingDefeatMorale.Clear();

            if( allyChange   != 0 ) { changeMorale( CHARACTER_TAG.ALLY, allyChange ); }
            if( enemyChange  != 0 ) { changeMorale( CHARACTER_TAG.ENEMY, enemyChange ); }
        }

        /// <summary>
        /// 死亡したキャラクターを攻撃対象としていた予約のうち、攻撃対象が全滅したものを強制的に行動終了させます。
        /// （攻撃対象の一部のみが死亡し、他に生存対象が残っている予約はそのまま継続されます）。
        /// </summary>
        private void ForceEndExhaustedReservations( in CharacterKey deadTargetKey )
        {
            var exhausted = _reservationQueue.RemoveDeadTargetFromAll( deadTargetKey );
            foreach( var reservation in exhausted )
            {
                ForceEndReservation( reservation );
            }
        }

        /// <summary>
        /// 実行出来なくなった予約(SkillActionReservationQueueから取り除いたもの)の使用者を、強制的に行動終了させます。
        /// 予約していたスキルは実行されず、スキルゲージも消費せずに(スキル本来のコスト・連携の上乗せ分とも予約時点では未消費のため)行動を終えます。
        /// 行動を1つ無駄にすること自体を不発の罰則とし、コストまでは失わせない方針です
        /// </summary>
        public void ForceEndReservation( SkillActionReservationData reservation )
        {
            var attacker = GetAlly( reservation.AttackerKey );
            if( attacker == null ) { return; }

            attacker.SetGhostActive( false );
            attacker.BattleLogic.ActionRangeCtrl.ClearMoveDirectionArrows();
            attacker.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesAllType();
            _stgCtrl.TileDataHdlr().ReleaseTile( reservation.GhostTileIndex );

            attacker.BattleParams.TmpParam.IsSkillQueued = false;
            attacker.BattleParams.TmpParam.EndAction();
            attacker.ClearCommandHistory();
        }

        /// <summary>
        /// 戦闘に参加している全キャラクターの戦闘ロジックを更新します。
        /// BattleRoutineControllerから、フェーズ(各ステート)の更新の後に毎フレーム呼び出されます。
        /// </summary>
        public void UpdateCharacterLogics()
        {
            foreach( var character in _characterDict.GetAllCharacters() )
            {
                // 配置フェーズ中の配置前キャラクター等、戦闘ロジックを持たないキャラクターは対象外とする
                if( null == character || null == character.BattleLogic ) { continue; }
                // 無効化されているキャラクター(撃破後等)は更新しない(MonoBehaviour.Update()で更新していた際と同じ扱いとする)
                if( !character.BattleLogic.isActiveAndEnabled ) { continue; }

                character.BattleLogic.UpdateLogic();
            }
        }

        public void ClearTileMeshesByType( TileMapType types )
        {
            foreach( var character in _characterDict.GetAllCharacters() )
            {
                var renderer = character.BattleLogic.ActionRangeCtrl.ActionableRangeRdr;
                renderer.ClearTileMeshesByType( types );
            }
        }

        /// <summary>
        /// すべてのキャラクターのタイルメッシュをクリアします。
        /// MEMO : ゴーストはここでは扱わない。ゴーストの表示は各キャラクターの行動(対象選択・スキルの実行・予兆の予約等)ごとに
        ///        そのキャラクター自身の分のみを切り替える(一括で消すと、他のキャラクターが予約中の着地先の表示まで消えてしまうため)
        /// </summary>
        public void ClearAllTileMeshes()
        {
            foreach( var character in _characterDict.GetAllCharacters() )
            {
                character.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesAllType();
            }
        }

        public void ClearAllMoveDirectionArrows()
        {
            foreach( var character in _characterDict.GetAllCharacters() )
            {
                character.BattleLogic.ActionRangeCtrl.ClearMoveDirectionArrows();
            }
        }

        /// <summary>
        /// キャラクターをリストから順番に取得します
        /// </summary>
        /// <returns>キャラクター</returns>
        public IEnumerable<Character> GetCharacterEnumerable( params CHARACTER_TAG[] tags )
        {
            foreach ( var character in _characterDict.GetAllCharacters() )
            {
                if ( tags.Contains( character.GetStatusRef.characterTag ) )
                {
                    yield return character;
                }
            }
        }

        public bool IsContains( in CharacterKey charaKey )
        {
            return _characterDict.IsContains( charaKey );
        }

        /// <summary>
        /// 全ての行動可能キャラクターの行動が終了したかを判定します
        /// </summary>
        /// <returns>全ての行動可能キャラクターの行動が終了したか</returns>
        public bool IsEndAllArmyWaitCommand( CHARACTER_TAG tag )
        {
            foreach( var c in _characterDict.GetCharacterList( tag ) )
            {
                if( !c.BattleParams.TmpParam.IsEndAction() )
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// ステージのボスキャラクターが倒されているかを取得します
        /// </summary>
        /// <status name="diedCharacterKey">倒されたキャラクターのハッシュキー</status>
        /// <returns>ボスキャラクターが設定されている上で倒されているか</returns>
        public bool IsDiedBossCharacter( in CharacterKey diedCharacterKey )
        {
            // ステージにボスが設定されているかのチェック
            if( _battleBossCharacterKey.CharacterTag != CHARACTER_TAG.NONE )
            {
                return ( diedCharacterKey == _battleBossCharacterKey );
            }

            return false;
        }

        /// <summary>
        /// ステージの庇護対象キャラクターが倒されているかを取得します
        /// </summary>
        /// <status name="diedCharacterKey">倒されたキャラクターのハッシュキー</status>
        /// <returns>庇護対象のキャラクターが設定されている上で倒されているか</returns>
        public bool IsDiedEscortCharacter( in CharacterKey diedCharacterKey )
        {
            // ステージ上に庇護対象のキャラクターが設定されているかのチェック
            if( _escortTargetCharacterKey.CharacterTag != CHARACTER_TAG.NONE )
            {
                return ( diedCharacterKey == _escortTargetCharacterKey );
            }

            return false;
        }

        /// <summary>
        /// 勝利・敗戦条件(ボス撃破・護衛対象撃破・全滅のいずれか)に、現在のHPから見て既に達しているかを判定します。
        /// _diedCharacterKeyはNotifyCharacterDied()(死亡アニメーション完了時)にならないと更新されないため、
        /// これに頼ると死亡演出の再生中(HPは既に0だが死亡通知はまだ)の判定が一拍遅れてしまいます。
        /// そのため、ここではCurHP&lt;=0かどうかを各キャラクターから直接確認します。
        /// クリア/ゲームオーバー処理の実行や内部状態の変更といった副作用は伴いません。
        /// キャラクターの行動終了時など、CheckVictoryOrDefeat()による正式な勝敗判定より前のタイミングで
        /// 「このまま他のフェーズへ遷移してよいか」を確認する用途を想定しています。
        /// </summary>
        public bool IsBattleEndConditionMet()
        {
            if ( _battleBossCharacterKey.CharacterTag != CHARACTER_TAG.NONE
                && IsCharacterDeadOrGone( _battleBossCharacterKey ) )
            {
                return true;
            }

            if ( _escortTargetCharacterKey.CharacterTag != CHARACTER_TAG.NONE
                && IsCharacterDeadOrGone( _escortTargetCharacterKey ) )
            {
                return true;
            }

            // CheckCharacterAnnihilated()は対象タグの人数が0の場合も真を返すため、
            // 1人も存在しないタグ(未配置状態等)を誤って全滅扱いしないよう人数を先に確認する
            return ( 0 < GetCharacterCount( CHARACTER_TAG.ENEMY ) && CheckCharacterAnnihilated( CHARACTER_TAG.ENEMY ) )
                || ( 0 < GetCharacterCount( CHARACTER_TAG.ALLY ) && CheckCharacterAnnihilated( CHARACTER_TAG.ALLY ) );
        }

        /// <summary>
        /// 指定キーのキャラクターが、既に死亡通知・破棄済み、またはHPが0になっているかを判定します
        /// </summary>
        public bool IsCharacterDeadOrGone( in CharacterKey key )
        {
            if ( !_characterDict.IsContains( key ) ) { return true; } // 死亡通知済みで既にリストから除去されている

            return _characterDict.Get( key ).GetStatusRef.IsDead();
        }

        /// <summary>
        /// 戦闘中に獲得したアニマを、生き残っている味方全員に経験値として等分します(端数は切り捨て)。
        /// 倒れた味方は既に一覧から除かれているため、等分する人数には含まれません
        /// </summary>
        /// <param name="totalAnima">戦闘中に獲得したアニマの総量</param>
        public void DistributeAnimaToAllies( int totalAnima )
        {
            int allyCount = GetCharacterCount( CHARACTER_TAG.ALLY );
            if( allyCount <= 0 ) { return; }

            int share = totalAnima / allyCount;
            foreach( var ally in GetCharacterEnumerable( CHARACTER_TAG.ALLY ) )
            {
                ally.GainExp( share );
            }
        }

        /// <summary>
        /// 戦闘の結果を部隊へ反映します。生き残った味方は、経験値の配分(DistributeAnimaToAllies)による成長を反映した上でHPとスキルゲージを全回復させ、
        /// 倒れた味方は部隊から除きます(出撃しなかった味方は変化しません)。
        /// 部隊から除くと残りの味方のcharacterIndexが詰められ、戦闘中のキャラクターと対応しなくなるため、戦闘の終了時に一度だけ呼び出してください
        /// </summary>
        public void ApplyResultToTroop( UserDomain userDomain )
        {
            foreach( var ally in GetCharacterEnumerable( CHARACTER_TAG.ALLY ) )
            {
                var status = ally.GetStatusRef;
                status.RecoverFully();
                userDomain.UpdateMember( status );
            }

            // 除く度に後ろの味方の位置が詰められるため、後ろから順に除く
            _diedAllyIndices.Sort();
            for( int i = _diedAllyIndices.Count - 1; 0 <= i; --i )
            {
                userDomain.DismissMember( _diedAllyIndices[i] );
            }
            _diedAllyIndices.Clear();
        }

        /// <summary>
        /// 勝利、敗戦判定を行います
        /// </summary>
        /// <status name="clearAnim">ステージクリア時のアニメーション呼び出し関数</status>
        /// <status name="overAnim">ゲームオーバー時のアニメーション呼び出し関数</status>
        /// <returns>勝利、敗戦処理に遷移するか否か</returns>
        public bool CheckVictoryOrDefeat( StageAnim clearAnim, StageAnim overAnim )
        {
            if (_diedCharacterKey.CharacterTag == CHARACTER_TAG.NONE) return false;
            
            // ステージにボスが設定されているかのチェック
            if (IsDiedBossCharacter(_diedCharacterKey))
            {
                clearAnim();
                return true;
            }

            if ( IsDiedEscortCharacter(_diedCharacterKey) )
            {
                overAnim();
                return true;
            }

            if ( CheckCharacterAnnihilated(_diedCharacterKey.CharacterTag ) )
            {
                if (_diedCharacterKey.CharacterTag == CHARACTER_TAG.ENEMY)
                {
                    clearAnim();
                }
                else if (_diedCharacterKey.CharacterTag == CHARACTER_TAG.ALLY)
                {
                    overAnim();
                }

                return true;
            }
            else
            {
                ResetDiedCharacter();
            }

            return false;
        }

        /// <summary>
        /// 対象軍勢が全滅しているかを確認します
        /// </summary>
        /// <status name="tag">軍勢のタグ</status>
        /// <returns>対象軍勢が全滅しているか</returns>
        public bool CheckCharacterAnnihilated( CHARACTER_TAG tag )
        {
            bool isAnnihilated = true;

            foreach( var c in _characterDict.GetCharacterList( tag ) )
            {
                if( !c.GetStatusRef.IsDead() )
                {
                    isAnnihilated = false;
                    break;
                }
            }

            return isAnnihilated;
        }        

        /// <summary>
        /// 現在選択しているグリッド上のキャラクターを取得します
        /// </summary>
        /// <returns>選択しているグリッド上のキャラクター</returns>
        public Character GetSelectCharacter()
        {
            TileDynamicData tileData = _stgCtrl.TileDataHdlr().GetTileDatas( _stgCtrl.GetCurrentGridIndex() ).Item2;

            return GetCharacter( tileData.CharaKey );
        }

        public Character GetTargetCharacter()
        {
            TileDynamicData tileData = _stgCtrl.TileDataHdlr().GetTileDatas( _stgCtrl.GetCurrentTargetIndex() ).Item2;

            return GetCharacter( tileData.CharaKey );
        }

        /// <summary>
        /// ハッシュテーブルから指定のタグとインデックスをキーとするキャラクターを取得します
        /// </summary>
        /// <status name="key">ハッシュキー</status>
        /// <returns>指定のキーに対応するキャラクター</returns>
        public Character GetCharacter( in CharacterKey key )
        {
            if( IsContains( key ) )
            {
                return _characterDict.Get( key );
            }
            else { return null; }
        }

        public Ally GetAlly( in CharacterKey key )
        {
            Character chara = GetCharacter( key );
            if( chara != null && chara.GetStatusRef.characterTag == CHARACTER_TAG.ALLY )
            {
                return ( Ally ) chara;
            }
            else { return null; }
        }

        public Enemy GetEnemy( in CharacterKey key )
        {
            Character chara = GetCharacter( key );
            if( chara != null && chara.GetStatusRef.characterTag == CHARACTER_TAG.ENEMY )
            {
                return ( Enemy ) chara;
            }
            else { return null; }
        }

        public Enemy GetOther( in CharacterKey key )
        {
            Character chara = GetCharacter( key );
            if( chara != null && chara.GetStatusRef.characterTag == CHARACTER_TAG.OTHER )
            {
                return ( Other ) chara;
            }
            else { return null; }
        }

        /// <summary>
        /// 対象のキャラクターにとって、最も近い視線上のキャラクターを取得します
        /// </summary>
        /// <status name="baseChara">対象キャラクター</status>
        /// <returns>最も近い視線上のキャラクター</returns>
        public List<Character> GetLineOfSightCharacters( Character baseChara, CHARACTER_TAG tag )
        {
            List<Character> list = new List<Character>();

            Vector3 basePos     = _stgCtrl.GetTileStaticData( baseChara.BattleParams.TmpParam.CurrentTileIndex ).CharaStandPos;
            Vector3 baseForward = baseChara.transform.forward;
            baseForward.y       = 0f;

            foreach( var c in _characterDict.GetCharacterList( tag ) )
            {
                Vector3 targetPos   = _stgCtrl.GetTileStaticData( c.BattleParams.TmpParam.CurrentTileIndex ).CharaStandPos;

                if( Methods.IsMatchForward( baseForward, basePos, targetPos ) )
                {
                    list.Add( c );
                }
            }

            return list;
        }

        public Character GetNearestCharacter( Character owner, List<CharacterKey> characterKeys )
        {
            Character retChara  = null;
            int totalRange      = int.MaxValue;

            foreach( var charaKey in characterKeys )
            {
                Character chara = _btlRtnCtrl.BtlCharaCdr.GetCharacter( charaKey );
                if( chara == null ) { continue; }

                int range = _stgCtrl.CalculateTotalRange( owner.BattleParams.TmpParam.CurrentTileIndex, chara.BattleParams.TmpParam.CurrentTileIndex );
                if( range < totalRange )
                {
                    totalRange = range;
                    retChara = chara;
                }
            }

            return retChara;
        }

        public Character GetNearestLineOfSightCharacter( Character baseChara, CHARACTER_TAG tag )
        {
            Character retChara = null;

            List<Character> charaList = GetLineOfSightCharacters( baseChara, tag );
            if( charaList.Count <= 0 ) { return null; }

            int totalRange = int.MaxValue;

            foreach( var chara in charaList )
            {
                int range = _stgCtrl.CalculateTotalRange( baseChara.BattleParams.TmpParam.CurrentTileIndex, chara.BattleParams.TmpParam.CurrentTileIndex );
                if( range < totalRange )
                {
                    totalRange  = range;
                    retChara    = chara;
                }
            }

            return retChara;
        }

        public Character GetNearestLineOfSightCharacter( Character baseChara, List<CharacterKey> keys )
        {
            Character retChara  = null;
            int totalRange      = int.MaxValue;
            Vector3 basePos     = _stgCtrl.GetTileStaticData( baseChara.BattleParams.TmpParam.CurrentTileIndex ).CharaStandPos;
            Vector3 baseForward = baseChara.transform.forward;
            baseForward.y       = 0f;

            foreach( var charaKey in keys )
            {
                Character chara = GetCharacter( charaKey );
                if( chara == null ) { continue; }

                Vector3 targetPos = _stgCtrl.GetTileStaticData( chara.BattleParams.TmpParam.CurrentTileIndex ).CharaStandPos;
                if( !Methods.IsMatchForward( baseForward, basePos, targetPos ) )
                {
                    continue;
                }

                int range = _stgCtrl.CalculateTotalRange( baseChara.BattleParams.TmpParam.CurrentTileIndex, chara.BattleParams.TmpParam.CurrentTileIndex );
                if( range < totalRange )
                {
                    totalRange  = range;
                    retChara    = chara;
                }
            }

            return retChara;
        }

        /// <summary>
        /// 指定されたキャラクタータグの総ユニット数を取得します
        /// </summary>
        /// <status name="tag">指定するキャラクターのタグ</status>
        /// <returns>指定タグの総ユニット数</returns>
        public int GetCharacterCount( CHARACTER_TAG tag )
        {
            switch( tag )
            {
                case CHARACTER_TAG.ALLY: return _characterDict.GetCharacterList( CHARACTER_TAG.ALLY ).Count;
                case CHARACTER_TAG.ENEMY: return _characterDict.GetCharacterList( CHARACTER_TAG.ENEMY ).Count;
                case CHARACTER_TAG.OTHER: return _characterDict.GetCharacterList( CHARACTER_TAG.OTHER ).Count;
                default: return -1;
            }
        }

        /// <summary>
        /// 直近の戦闘で死亡したキャラクターのキャラクタータグを設定します
        /// </summary>
        /// <status name="tag">死亡したキャラクターのキャラクタータグ</status>
        public void SetDiedCharacterKey( in CharacterKey key ) { _diedCharacterKey = key; }

        /// <summary>
        /// 対象とする軍勢の全てのキャラクターを待機済みに変更します
        /// 主にターンを終了させる際に使用します
        /// </summary>
        /// /// <status name="tag">指定する軍勢のタグ</status>
        public void ApplyAllArmyEndAction( CHARACTER_TAG tag )
        {
            foreach( var c in _characterDict.GetCharacterList( tag ) )
            {
                c.BattleParams.TmpParam.EndAction();
            }
        }

        /// <summary>
        /// ダメージ予測を適応します
        /// </summary>
        /// <status name="attacker">攻撃キャラクター</status>
        /// <status name="target">標的キャラクター</status>
        public void ApplyDamageExpect( Character attacker, Character target )
        {
            if( target == null )
            {
                return;
            }

            var ( single, total ) = CalculateExpectedHpChange( attacker, target );
            target.BattleParams.TmpParam.SetExpectedHpChange( single, total );
        }

        /// <summary>
        /// attacker が target を攻撃した場合の予測HP変動量を計算します(target側への副作用はありません)。
        /// 複数対象への予測値をまとめて算出したい場合などに使用してください。
        /// </summary>
        /// <returns>単発攻撃の予測変動量、複数回攻撃を考慮した予測総変動量</returns>
        public ( int single, int total ) CalculateExpectedHpChange( Character attacker, Character target )
        {
            // 対象選択に遷移するスキルを使用中であれば、スキルの種類に応じてHPの変動量を予測する
            if( TryGetToggledTransitSkill( attacker, out var skillID ) )
            {
                switch( ActiveSkillsData.data[( int ) skillID].ActionType )
                {
                    case ActionType.HEAL:
                        // ダメージではなく回復量(HPの増加)を予測する
                        int heal = HealForecaster.Forecast( attacker, target, skillID );
                        return ( heal, heal );
                    case ActionType.DEBUFF:
                        // 弱体化・状態異常の付与のみを行い、HPは変動させない
                        return ( 0, 0 );
                }
            }

            var forecast = ForecastAttack( attacker, target );

#if UNITY_EDITOR
            if( TryOverrideDamageForDebug( attacker, target, out var overridden ) ) { return overridden; }
#endif // UNITY_EDITOR

            return ( -forecast.SingleDamage, -forecast.TotalDamage );
        }

        /// <summary>
        /// attacker が target を攻撃した場合の結果を予測します。
        /// 他のキャラクターの状態に左右される効果(自陣営から吸い取ったHPによる攻撃力の加算、手前の相手を貫通することによる攻撃力倍率の低下)も含めるため、
        /// AttackForecasterを直接使用せず、こちらを使用してください
        /// </summary>
        /// <param name="useSkillID">攻撃時に使用するスキル。ActiveSkillID.NONEの場合は現在の状態(適用中のスキル)のまま予測します</param>
        /// <param name="targetUseSkillID">標的が攻撃を受ける際に使用するスキル。ActiveSkillID.NONEの場合は現在の状態のまま予測します</param>
        public AttackForecast ForecastAttack( Character attacker, Character target, ActiveSkillID useSkillID = ActiveSkillID.NONE, ActiveSkillID targetUseSkillID = ActiveSkillID.NONE )
        {
            int addAtk = 0;
            if( TryGetLifeDrainSkill( attacker, useSkillID, out var drainSkillID ) )
            {
                addAtk = LifeDrainForecaster.ConvertToAtk( ForecastLifeDrains( attacker, drainSkillID ), drainSkillID );
            }

            float addAtkMag = 0f;
            if( TryGetUsingSkill( attacker, useSkillID, ActiveSkillsData.IsPierceFalloffSkill, out var pierceSkillID ) )
            {
                addAtkMag = -ActiveSkillsData.data[( int ) pierceSkillID].PierceAtkMagFalloff * CountPiercedOpponents( attacker, target );
            }

            return AttackForecaster.Forecast( attacker, target, useSkillID, addAtk, targetUseSkillID, addAtkMag );
        }

        /// <summary>
        /// 直線状に貫通する攻撃が、targetに当たるまでに貫通する相手の数(attackerとtargetの間の直線上にいる、attackerの敵対勢力の数)を求めます。
        /// MEMO : 直線状の攻撃は間の相手全員に当たるため、攻撃対象の一覧を受け取らなくても、位置関係のみで何体目に当たるかが決まります
        /// </summary>
        private int CountPiercedOpponents( Character attacker, Character target )
        {
            int attackerTile    = attacker.BattleParams.TmpParam.CurrentTileIndex;
            int targetTile      = target.BattleParams.TmpParam.CurrentTileIndex;
            int distance        = _stgCtrl.CalculateTotalRange( attackerTile, targetTile );
            var isOpponent      = BattleLogicBase.IsOpponentFaction[( int ) attacker.GetStatusRef.characterTag];

            return _characterDict.GetAllCharacters().Count( chara =>
            {
                if( chara == target || !isOpponent( chara.GetStatusRef.characterTag ) ) { return false; }

                // attackerとtargetは同じ行または列にいるため、経由しても距離が変わらないタイルは、間の直線上のタイルのみとなる
                int tile = chara.BattleParams.TmpParam.CurrentTileIndex;
                return _stgCtrl.CalculateTotalRange( attackerTile, tile ) + _stgCtrl.CalculateTotalRange( tile, targetTile ) == distance;
            } );
        }

        /// <summary>
        /// 撃破による士気の変動の集計を、空の状態で生成します
        /// </summary>
        public DefeatMoraleTally CreateDefeatMoraleTally() => new DefeatMoraleTally( _moraleHdlr );

        /// <summary>
        /// attackerが単独で攻撃した場合に倒れる攻撃対象を予測し、撃破による士気の変動として集計します(反撃で攻撃者が倒れる場合は含みません)
        /// </summary>
        /// <param name="attacker">攻撃者(使用するスキルは使用ONにしておくこと)</param>
        /// <param name="targetKeys">攻撃対象</param>
        public DefeatMoraleTally ForecastDefeatMorale( Character attacker, IEnumerable<CharacterKey> targetKeys )
        {
            var tally = CreateDefeatMoraleTally();
            foreach( var key in targetKeys )
            {
                var target = GetCharacter( key );
                if( target == null ) { continue; }

                tally.AddIfDefeated( target, CalculateExpectedHpChange( attacker, target ).total, attacker.GetStatusRef.characterTag, attacker.GetStatusRef.Level );
            }

            return tally;
        }

        /// <summary>
        /// 自陣営のHPを吸い取るスキルを使用した場合に、吸い取る相手と量を求めます
        /// </summary>
        public List<LifeDrainForecaster.Drain> ForecastLifeDrains( Character user, ActiveSkillID skillID )
        {
            return LifeDrainForecaster.Forecast( user, _characterDict.GetCharacterList( user.GetStatusRef.characterTag ), skillID );
        }

        /// <summary>
        /// 適用中(使用ON)のスキルによって吸い取られる相手と量を求めます。自陣営のHPを吸い取るスキルを適用していない場合は空を返します
        /// </summary>
        public List<LifeDrainForecaster.Drain> ForecastAppliedLifeDrains( Character user )
        {
            return TryGetLifeDrainSkill( user, ActiveSkillID.NONE, out var skillID ) ? ForecastLifeDrains( user, skillID ) : new List<LifeDrainForecaster.Drain>();
        }

        /// <summary>
        /// 装備中のスキルのうち、適用中、またはこれから使用する(useSkillID)、自陣営のHPを吸い取るスキルを取得します
        /// </summary>
        private static bool TryGetLifeDrainSkill( Character user, ActiveSkillID useSkillID, out ActiveSkillID skillID )
        {
            return TryGetUsingSkill( user, useSkillID, ActiveSkillsData.IsLifeDrainSkill, out skillID );
        }

        /// <summary>
        /// 装備中のスキルのうち、適用中、またはこれから使用する(useSkillID)、条件に合うスキルを取得します
        /// </summary>
        private static bool TryGetUsingSkill( Character user, ActiveSkillID useSkillID, Func<ActiveSkillID, bool> predicate, out ActiveSkillID skillID )
        {
            for( int i = 0; i < Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                skillID = user.GetEquipSkillID( i );
                if( !predicate( skillID ) ) { continue; }
                if( skillID == useSkillID || user.BattleParams.IsSkillApplied( skillID ) ) { return true; }
            }

            skillID = ActiveSkillID.NONE;
            return false;
        }

        /// <summary>
        /// 指定のキャラクターが、対象選択に遷移するスキル(攻撃・回復・弱体化等)の使用をONにしているかを判定し、そのスキルを取得します
        /// </summary>
        public static bool TryGetToggledTransitSkill( Character chara, out ActiveSkillID skillID )
        {
            skillID = ActiveSkillID.NONE;
            if( null == chara || null == chara.BattleLogic ) { return false; }
            if( !chara.BattleLogic.IsSkillToggledTransitActionState( out int equipIndex ) ) { return false; }

            skillID = chara.GetEquipSkillID( equipIndex );
            return true;
        }

        /// <summary>
        /// フェーズ終了時に全てのキャラクターの行動可能状態などをリセットします
        /// </summary>
        public void AdjustAllCharactersEndOfPhase()
        {
            for( int i = 0; i < ( int ) CHARACTER_TAG.NUM; ++i )
            {
                foreach( var c in _characterDict.GetCharacterList( ( CHARACTER_TAG ) i ) )
                {
                    c.BattleLogic.BePossibleAction();
                    c.EstablishBaseRotation();
                }
            }
        }

        /// <summary>
        /// 死亡キャラクターのキャラクタータグをリセットします
        /// </summary>
        public void ResetDiedCharacter()
        {
            _diedCharacterKey.CharacterTag      = CHARACTER_TAG.NONE;
            _diedCharacterKey.CharacterIndex    = -1;
        }


        /// <summary>
        /// ターン開始時の各軍への処理
        /// </summary>
        /// <param name="tag"></param>
        public void ApplyTurnStartProccessingForGroup( CHARACTER_TAG tag )
        {
            _groundworkReg.AdvanceTurn( tag );
            _statusEffectReg.AdvanceTurn( tag );

            foreach( var c in _characterDict.GetCharacterList( tag ) )
            {
                c.BattleLogic.RemoveBuffEffect();
                c.GetStatusRef.RecoverySkillGauge( c.BattleParams.ModifiedParam.recoverySkillGauge );
            }
        }

        private void PlaceCharacterAtStartPosition( Character chara, int initGridIndex, Direction initDir )
        {
            // 向きの値を設定
            Quaternion[] rot = new Quaternion[( int ) Direction.NUM];
            for( int i = 0; i < ( int ) Direction.NUM; ++i )
            {
                rot[i] = Quaternion.AngleAxis( 90 * i, Vector3.up );
            }

            chara.BattleParams.TmpParam.CurrentTileIndex = initGridIndex;                                       // ステージ上のグリッド位置の設定
            chara.SetPosition( _stgCtrl.GetTileStaticData( initGridIndex ).CharaStandPos ); // 味方の画面上の位置を設定
            chara.SetRotation( rot[( int ) initDir] );                                      // 向きを設定
            _stgCtrl.GetTileDynamicData( initGridIndex ).SetExistCharacter( chara );                            // 対応するグリッドに立っているキャラクターを登録
        }

        // =========================================================
        // デバッグ用
        // =========================================================
#if UNITY_EDITOR
        /// <summary>
        /// デバッグメニューのルール上書き(RULE OVERRIDE)の設定に応じて、ダメージの予測HP変動量を上書きします。
        /// 実際のダメージ適用もHPゲージの予測表示もこの予測値を使うため、両方に反映されます。
        /// AIの思考(AttackForecasterを直接使用)には影響しないため、AIは通常どおりの判断を行います
        /// </summary>
        /// <returns>上書きを行ったか</returns>
        private bool TryOverrideDamageForDebug( Character attacker, Character target, out ( int single, int total ) hpChange )
        {
            hpChange = ( 0, 0 );
            if( _debugSettings == null || attacker == null ) { return false; }

            bool isAttackerAlly = attacker.GetCharacterKey().CharacterTag == CHARACTER_TAG.ALLY;
            bool isTargetAlly   = target.GetCharacterKey().CharacterTag == CHARACTER_TAG.ALLY;

            // 味方以外から受けるダメージを無効化する
            if( _debugSettings.AllyNoDamage && isTargetAlly && !isAttackerAlly )
            {
                return true;
            }

            // 味方以外への攻撃を、残りHP分のダメージにする(一撃目で倒れるよう、単発・総量とも残りHP)
            if( _debugSettings.AllyOneHitKill && isAttackerAlly && !isTargetAlly )
            {
                int curHp = target.GetStatusRef.CurHP;
                hpChange  = ( -curHp, -curHp );
                return true;
            }

            return false;
        }
#endif // UNITY_EDITOR
    }
}