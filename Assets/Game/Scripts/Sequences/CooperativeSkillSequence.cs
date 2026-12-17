using Frontier.Battle;
using Frontier.Combat;
using Frontier.Entities;
using Frontier.UI;
using System.Collections.Generic;
using System.Linq;
using Zenject;
using static Constants;

namespace Frontier.Sequences
{
    /// <summary>
    /// 連携スキルシーケンス。
    /// コマンド名を表示した後、エントリを「組」(同時に発動する攻撃のまとまり)ごとに順番に発動し、全エントリが完了したら終了します。
    /// 組は、エントリの並び順に、直前のエントリたちと攻撃対象が重ならない限り同じ組へ加えて作ります(BuildWaves)。
    /// 次の組は、今の組の全エントリが予定していた命中を全て与え終えた(最後のダメージが表示された)瞬間に発動します
    /// (命中を与え終えないままスキルが終了した場合も、その時点で与え終えたものとみなします)。
    /// カメラは、直前のCooperativeVortexIntroSequenceが開始した連携攻撃用のカメラを引き継いで使い続け、
    /// 各組の発動タイミングで、その組の使用者へ注目させます(BattleCameraController.FocusCooperativeAttackers)。全エントリの完了後、通常のカメラの位置へ戻り終えてから終了します。
    /// なお、全エントリの完了時に、予定のヒットが残ったままHPが0以下となっている参加者がいれば、倒れたことを確定させ、その死亡アニメーションの完了を待ってからカメラを戻します(ConfirmPendingDefeats)。
    /// </summary>
    public class CooperativeSkillSequence : ISequence
    {
        private enum Phase { SHOW_COMMAND_NAME, ACTIVATING, FINISHING, WAITING_PENDING_DEATHS, RETURNING_CAMERA }

        private const string COOPERATIVE_COMMAND_NAME     = "Cooperation Attack";
        private const float  COOPERATIVE_COMMAND_DURATION = 0.85f;

        [Inject] private BattleRoutineController _btlRtnCtrl  = null;

        private readonly List<CooperativeSkillEntry> _entries;

        private Phase  _phase;
        private int    _nextWaveIndex;          // 次に発動する組
        private bool[] _finished;

        // 同時に発動するエントリの組(エントリの添字の一覧)。発動する順に並ぶ
        private readonly List<List<int>> _waves = new List<List<int>>();

        // 連携に参加したキャラクター(各エントリの使用者と攻撃対象)。終了時の後片付けの対象
        private readonly List<Character> _participants = new List<Character>();

        // 全エントリの完了時に、倒れたことを確定させた(予定のヒットが残っていた)参加者の、死亡アニメーションの完了待ち
        private readonly DeathAnimationWaiter _pendingDeathWaiter = new DeathAnimationWaiter();

        public CooperativeSkillSequence( List<CooperativeSkillEntry> entries )
        {
            _entries = entries;
        }

        public void Start()
        {
            _nextWaveIndex = 0;
            _finished      = new bool[_entries.Count];
            _phase         = Phase.SHOW_COMMAND_NAME;

            foreach( var entry in _entries ) { entry.SkillAction.IsCooperative = true; }

            AssignRemainingCooperativeHits();
            CollectParticipants();
            BuildWaves();

            // コマンド名表示前に全エントリのゴーストを非表示
            foreach( var entry in _entries )
            {
                entry.SkillAction.OnBeforeNameDisplay();
            }

            _btlRtnCtrl.BtlPresenter.SetActiveParameterWindows( false );
            FocusWave( 0 );

            _btlRtnCtrl.BtlPresenter.ShowCommandNameUI( COOPERATIVE_COMMAND_NAME, COOPERATIVE_COMMAND_DURATION, () => _phase = Phase.ACTIVATING );
        }

        /// <summary>
        /// 全エントリの攻撃対象を集計し、対象キャラクターごとに連携全体で予定されているヒット数を設定します。
        /// 最後のヒットまでは死亡判定を行わず被弾モーションを再生させるために使用します(BattleLogicBase.ReceiveAttackHit 参照)。
        /// </summary>
        private void AssignRemainingCooperativeHits()
        {
            var hitCounts = new Dictionary<CharacterKey, int>();
            foreach( var entry in _entries )
            {
                if( entry.AttackTargetCharaKeys == null ) { continue; }

                foreach( var targetKey in entry.AttackTargetCharaKeys )
                {
                    hitCounts.TryGetValue( targetKey, out int count );
                    hitCounts[targetKey] = count + entry.SkillAction.HitNumPerTarget;
                }
            }

            foreach( var pair in hitCounts )
            {
                var target = _btlRtnCtrl.BtlCharaCdr.GetCharacter( pair.Key );
                target?.BattleParams.TmpParam.SetRemainingCooperativeHits( pair.Value );
            }
        }

        /// <summary>
        /// エントリを、同時に発動する組に分けます。
        /// エントリの並び順に、今の組のどのエントリとも攻撃対象が重ならなければ今の組へ加え、重なる場合は新しい組を始めます
        /// (同じ対象への攻撃は、前の攻撃の最後のダメージが表示されてから発動させるため)
        /// </summary>
        private void BuildWaves()
        {
            _waves.Clear();

            List<int> wave              = null;
            var       waveTargetKeys    = new HashSet<CharacterKey>();
            for( int i = 0; i < _entries.Count; ++i )
            {
                var targetKeys  = _entries[i].AttackTargetCharaKeys ?? new List<CharacterKey>();
                bool overlaps   = targetKeys.Any( key => waveTargetKeys.Contains( key ) );
                if( wave == null || overlaps )
                {
                    wave = new List<int>();
                    _waves.Add( wave );
                    waveTargetKeys.Clear();
                }

                wave.Add( i );
                waveTargetKeys.UnionWith( targetKeys );
            }
        }

        public bool Update()
        {
            if( _phase == Phase.SHOW_COMMAND_NAME ) { return false; }

            // ACTIVATING に入った最初のフレームで先頭の組を即時発動
            if( _phase == Phase.ACTIVATING && _nextWaveIndex == 0 )
            {
                ActivateWave( 0 );
            }

            for( int i = 0; i < _entries.Count; ++i )
            {
                if( !IsStarted( i ) || _finished[i] ) { continue; }
                _finished[i] = _entries[i].SkillAction.Update();
            }

            if( _phase == Phase.ACTIVATING )
            {
                if( _nextWaveIndex < _waves.Count )
                {
                    if( HasCurrentWaveDealtAllHits() ) { ActivateWave( _nextWaveIndex ); }
                }
                else
                {
                    _phase = Phase.FINISHING;
                }
            }

            if( _phase == Phase.FINISHING )
            {
                for( int i = 0; i < _finished.Length; ++i )
                {
                    if( !_finished[i] ) { return false; }
                }

                ConfirmPendingDefeats();
                _phase = Phase.WAITING_PENDING_DEATHS;
            }

            if( _phase == Phase.WAITING_PENDING_DEATHS )
            {
                if( !_pendingDeathWaiter.Update() ) { return false; }

                _btlRtnCtrl.GetBtlCameraCtrl.BeginReturnCooperativeCamera( _entries[_entries.Count - 1].Attacker );
                _phase = Phase.RETURNING_CAMERA;
            }

            if( _phase == Phase.RETURNING_CAMERA ) { return _btlRtnCtrl.GetBtlCameraCtrl.IsCooperativeCameraReturned(); }

            return false;
        }

        /// <summary>
        /// 直前に発動した組の全エントリが、予定していた命中を全て与え終えたか(またはスキルを終えたか)を返します
        /// </summary>
        private bool HasCurrentWaveDealtAllHits()
        {
            foreach( int index in _waves[_nextWaveIndex - 1] )
            {
                if( !_finished[index] && !_entries[index].SkillAction.HasDealtAllHits ) { return false; }
            }
            return true;
        }

        /// <summary>
        /// 指定のエントリが既に発動しているか(発動済みの組に含まれるか)を返します
        /// </summary>
        private bool IsStarted( int entryIndex )
        {
            for( int w = 0; w < _nextWaveIndex; ++w )
            {
                if( _waves[w].Contains( entryIndex ) ) { return true; }
            }
            return false;
        }

        public void End()
        {
            foreach( var entry in _entries )
            {
                entry.SkillAction.End();

                // 対象へ向き直った結果、斜めを向いたままにならないよう、縦軸・横軸に沿う向きへ向き直らせる
                if( null != entry.Attacker ) { entry.Attacker.OrderRotateToNearestAxis(); }
            }

            // 確認画面で設定された合計ダメージの予測値を取り除く
            foreach( var participant in _participants )
            {
                if( null != participant ) { participant.BattleParams.TmpParam.SetExpectedHpChange( 0, 0 ); }
            }

            // 連携に参加した全キャラクターの行動終了を、連携攻撃が完全に終わったこのタイミングでまとめて確定する
            foreach( var entry in _entries )
            {
                ( entry.Attacker as Player )?.FinalizeCommand( COMMAND_TAG.SKILL );
            }

            // 通常攻撃と同様に、スキルの効果(自己バフ等)・バフエフェクトは戦闘1回限りのため、ここで取り除く
            CombatSequenceCleanup.ResetParticipants( _participants );

            _btlRtnCtrl.GetBtlCameraCtrl.EndCooperativeCamera();
            _btlRtnCtrl.BtlPresenter.SetActiveParameterWindows( true );
        }

        /// <summary>
        /// 連携に参加したキャラクターを集めます。
        /// 攻撃対象は死亡するとキーで取得出来なくなるため、ダメージを与える前(シーケンスの開始時)に参照を確保しておきます
        /// </summary>
        private void CollectParticipants()
        {
            _participants.Clear();
            foreach( var entry in _entries )
            {
                CombatSequenceCleanup.CollectParticipants( entry.Attacker, entry.AttackTargetCharaKeys, _btlRtnCtrl.BtlCharaCdr, _participants );
                CombatSequenceCleanup.AddUnique( _participants, entry.Target );
            }
        }

        /// <summary>
        /// 予定していたヒットが残ったままHPが0以下となっている参加者について、倒れたことを確定させ、死亡アニメーションの完了を待つ対象とします。
        /// 予定のヒット数と実際に与えたヒット数が食い違った場合でも、HPが0のまま生き残らないようにするための安全策です。
        /// 後片付け(ResetParticipants)で残りヒット数が0に戻されると判定出来なくなるため、全エントリの完了時、Endより前に行います
        /// </summary>
        private void ConfirmPendingDefeats()
        {
            _pendingDeathWaiter.Clear();
            foreach( var participant in _participants )
            {
                if( null == participant || null == participant.BattleLogic ) { continue; }

                if( participant.BattleLogic.ConfirmPendingDefeat() ) { _pendingDeathWaiter.Track( participant ); }
            }
        }

        /// <summary>
        /// 指定の組の全エントリを同時に発動します
        /// </summary>
        private void ActivateWave( int waveIndex )
        {
            FocusWave( waveIndex );

            foreach( int index in _waves[waveIndex] )
            {
                _entries[index].SkillAction.Start();
            }
            _nextWaveIndex = waveIndex + 1;
        }

        /// <summary>
        /// これから発動する組へカメラを注目させます。
        /// 追従を用いない設定の場合に備えて、以降の組も含めた全員の位置と、指定の組のみの位置も渡します
        /// </summary>
        private void FocusWave( int waveIndex )
        {
            var remaining = _waves.Skip( waveIndex ).SelectMany( wave => wave ).Select( index => _entries[index] );
            var current   = _waves[waveIndex].Select( index => _entries[index] );

            _btlRtnCtrl.GetBtlCameraCtrl.FocusCooperativeAttackers(
                current.Select( entry => entry.Attacker ),
                CooperativeSkillEntry.CollectFramingPositions( remaining ),
                CooperativeSkillEntry.CollectFramingPositions( current ) );
        }
    }
}
