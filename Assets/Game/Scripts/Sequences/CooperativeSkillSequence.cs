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
    /// 次の組は、今の組の全エントリが最初の命中を与えた(最初のダメージが表示された)瞬間に発動します。多段攻撃であっても残りの命中は待たず、次の組の攻撃と並行して続きます
    /// (命中を与えないままスキルが終了した場合も、その時点で与えたものとみなします)。
    /// 組を発動する度に、それまでに攻撃を繋げた人数に応じて士気を上昇させます(RaiseMorale)。上昇した士気による攻撃力等への効果は、終了時に反映します。
    /// カメラは、直前のCooperativeVortexIntroSequenceが開始した連携攻撃用のカメラを引き継いで使い続け、
    /// 各組の発動タイミングで、その組の使用者へ注目させます(BattleCameraController.FocusCooperativeAttackers)。全エントリの完了後、通常のカメラの位置へ戻り終えてから終了します。
    /// 複数のエントリ(使用者)から攻撃される対象については、その対象を攻撃する最後のエントリがスキルの処理を終えた時点で、受けた合計ダメージを表示します
    /// (倒した対象の死亡アニメーションの完了は待ちません。1つのエントリからしか攻撃されない対象は、多段攻撃であっても表示しません)。
    /// カメラを戻すのは、全エントリの完了(倒した対象の死亡アニメーションの完了を含む)と、合計ダメージの表示の終了の両方を待ってからです。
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

        // 合計ダメージを表示する(複数のエントリから攻撃される)対象と、その対象を攻撃するエントリの添字の一覧。表示したものから取り除く
        private readonly List<( Character target, List<int> entryIndices )> _pendingTotals = new List<( Character, List<int> )>();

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

            AssignCooperativeHits();
            CollectParticipants();
            CollectPendingTotals();
            BuildWaves();

            // コマンド名表示前に全エントリのゴーストを非表示
            foreach( var entry in _entries )
            {
                entry.SkillAction.OnBeforeNameDisplay();
            }

            _btlRtnCtrl.BtlCharaCdr.HoldMoraleEffects( true );
            _btlRtnCtrl.BtlPresenter.SetActiveParameterWindows( false );
            FocusWave( 0 );

            _btlRtnCtrl.BtlPresenter.ShowCommandNameUI( COOPERATIVE_COMMAND_NAME, COOPERATIVE_COMMAND_DURATION, () => _phase = Phase.ACTIVATING );
        }

        /// <summary>
        /// 全エントリの攻撃対象を集計し、対象キャラクターごとに連携全体で予定されているヒット数を設定します。
        /// 最後のヒットまでは死亡判定を行わず被弾モーションを再生させるために使用します(BattleLogicBase.ReceiveAttackHit 参照)。
        /// 併せて、対象を倒した場合の士気の上昇量の計算に用いる、対象を攻撃するキャラクターの平均レベルも設定します
        /// </summary>
        private void AssignCooperativeHits()
        {
            var hitCounts       = new Dictionary<CharacterKey, int>();
            var attackerLevels  = new Dictionary<CharacterKey, List<int>>();
            foreach( var entry in _entries )
            {
                if( entry.AttackTargetCharaKeys == null ) { continue; }

                foreach( var targetKey in entry.AttackTargetCharaKeys )
                {
                    hitCounts.TryGetValue( targetKey, out int count );
                    hitCounts[targetKey] = count + entry.SkillAction.HitNumPerTarget;

                    if( !attackerLevels.TryGetValue( targetKey, out var levels ) ) { attackerLevels[targetKey] = levels = new List<int>(); }
                    levels.Add( entry.Attacker.GetStatusRef.Level );
                }
            }

            foreach( var pair in hitCounts )
            {
                var target = _btlRtnCtrl.BtlCharaCdr.GetCharacter( pair.Key );
                if( target == null ) { continue; }

                target.BattleParams.TmpParam.SetRemainingCooperativeHits( pair.Value );
                target.BattleParams.TmpParam.SetCooperativeAttackerLevel( ( float ) attackerLevels[pair.Key].Average() );
            }
        }

        /// <summary>
        /// エントリを、同時に発動する組に分けます。
        /// エントリの並び順に、今の組のどのエントリとも攻撃対象が重ならなければ今の組へ加え、重なる場合は新しい組を始めます
        /// (同じ対象への攻撃は、前の攻撃の最初のダメージが表示されてから発動させるため)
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
                // 攻撃対象がガードスキルを使用している場合はガードモーションを再生(単独のスキル攻撃と同様)
                foreach( var participant in _participants ) { participant.BattleLogic.SetGuardMotion( true ); }
                ActivateWave( 0 );
            }

            for( int i = 0; i < _entries.Count; ++i )
            {
                if( !IsStarted( i ) || _finished[i] ) { continue; }
                _finished[i] = _entries[i].SkillAction.Update();
            }

            // 対象を攻撃する最後のエントリがスキルの処理を終えたら、倒した対象の死亡アニメーションの完了を待たずに合計ダメージを表示する
            ShowFinishedDamageTotals();

            if( _phase == Phase.ACTIVATING )
            {
                if( _nextWaveIndex < _waves.Count )
                {
                    if( HasCurrentWaveDealtFirstHit() ) { ActivateWave( _nextWaveIndex ); }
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

                // 合計ダメージの表示が終わるまでは次へ進まない
                if( 0 < _pendingTotals.Count || _btlRtnCtrl.BtlPresenter.IsShowingCooperativeDamageTotal() ) { return false; }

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
        /// 直前に発動した組の全エントリが、最初の命中を与えたか(またはスキルを終えたか)を返します
        /// </summary>
        private bool HasCurrentWaveDealtFirstHit()
        {
            foreach( int index in _waves[_nextWaveIndex - 1] )
            {
                if( !_finished[index] && !_entries[index].SkillAction.HasDealtFirstHit ) { return false; }
            }
            return true;
        }

        /// <summary>
        /// 指定のエントリが発動済みで、スキル自体の処理を終えたか(倒した対象の死亡アニメーションの完了は問いません)を返します
        /// </summary>
        private bool IsActionFinished( int entryIndex )
        {
            return IsStarted( entryIndex ) && ( _finished[entryIndex] || _entries[entryIndex].SkillAction.IsActionFinished );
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

            // 確認画面で設定された合計ダメージの予測値と、ガードモーションを取り除く
            foreach( var participant in _participants )
            {
                if( null == participant ) { continue; }

                participant.BattleParams.TmpParam.SetExpectedHpChange( 0, 0 );
                // ガードスキルを使用していた場合はガードモーションを戻す(使用情報のリセットより先に行う)
                participant.BattleLogic.SetGuardMotion( false );
            }

            // 連携に参加した全キャラクターの行動終了を、連携攻撃が完全に終わったこのタイミングでまとめて確定する
            foreach( var entry in _entries )
            {
                ( entry.Attacker as Player )?.FinalizeCommand( COMMAND_TAG.SKILL );
            }

            // 通常攻撃と同様に、スキルの効果(自己バフ等)・バフエフェクトは戦闘1回限りのため、ここで取り除く
            CombatSequenceCleanup.ResetParticipants( _participants );

            _btlRtnCtrl.GetBtlCameraCtrl.EndCooperativeCamera();
            _btlRtnCtrl.GetBtlCameraCtrl.EndCooperativeFocusTint();    // CooperativeVortexIntroSequenceで開始した、当事者以外を染める表示を戻す
            _btlRtnCtrl.BtlCharaCdr.HoldMoraleEffects( false );
            _btlRtnCtrl.BtlPresenter.RefreshParameterWindows();
            _btlRtnCtrl.BtlPresenter.SetActiveParameterWindows( true );
        }

        /// <summary>
        /// 連携に参加したキャラクターを集めます。
        /// 攻撃対象は死亡するとキーで取得出来なくなるため、ダメージを与える前(シーケンスの開始時)に参照を確保しておきます
        /// </summary>
        private void CollectParticipants()
        {
            CooperativeSkillEntry.CollectParticipants( _entries, _btlRtnCtrl.BtlCharaCdr, _participants );
        }

        /// <summary>
        /// 複数のエントリから攻撃される対象と、その対象を攻撃するエントリを集めます。
        /// 攻撃対象は死亡するとキーで取得出来なくなるため、ダメージを与える前(シーケンスの開始時)に参照を確保しておきます
        /// </summary>
        private void CollectPendingTotals()
        {
            _pendingTotals.Clear();

            var entryIndicesByKey = new Dictionary<CharacterKey, List<int>>();
            for( int i = 0; i < _entries.Count; ++i )
            {
                if( _entries[i].AttackTargetCharaKeys == null ) { continue; }

                foreach( var key in _entries[i].AttackTargetCharaKeys )
                {
                    if( !entryIndicesByKey.TryGetValue( key, out var indices ) ) { entryIndicesByKey[key] = indices = new List<int>(); }
                    if( !indices.Contains( i ) ) { indices.Add( i ); }
                }
            }

            foreach( var pair in entryIndicesByKey )
            {
                if( pair.Value.Count < 2 ) { continue; }

                var target = _btlRtnCtrl.BtlCharaCdr.GetCharacter( pair.Key );
                if( null != target ) { _pendingTotals.Add( ( target, pair.Value ) ); }
            }
        }

        /// <summary>
        /// 合計ダメージを表示する対象のうち、その対象を攻撃する全エントリがスキルの処理を終えたものについて、受けた合計ダメージを表示します。
        /// 後片付け(ResetParticipants)で合計が0に戻されるため、Endより前に行います
        /// </summary>
        private void ShowFinishedDamageTotals()
        {
            for( int i = _pendingTotals.Count - 1; 0 <= i; --i )
            {
                var ( target, entryIndices ) = _pendingTotals[i];
                if( !entryIndices.All( IsActionFinished ) ) { continue; }

                var tmpParam = target.BattleParams.TmpParam;
                if( 0 < tmpParam.CooperativeHitsReceived ) { _btlRtnCtrl.BtlPresenter.ShowCooperativeDamageTotal( target, tmpParam.CooperativeHpChangeTotal ); }
                _pendingTotals.RemoveAt( i );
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

            RaiseMorale( waveIndex );
        }

        /// <summary>
        /// 指定の組が攻撃を繋げたことによる士気の上昇を反映します。
        /// 上昇量は、その組の発動の前後での、攻撃を繋げた人数に応じた累計の差です(1人目のみの時点では0。同時に発動した人数分はまとめて上昇します)
        /// </summary>
        private void RaiseMorale( int waveIndex )
        {
            int before = _waves.Take( waveIndex ).Sum( wave => wave.Count );
            int after  = before + _waves[waveIndex].Count;
            int gain   = MoraleGainData.CalcCooperativeGain( after ) - MoraleGainData.CalcCooperativeGain( before );

            _btlRtnCtrl.ChangeMorale( _entries[0].Attacker.GetStatusRef.characterTag, gain );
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
