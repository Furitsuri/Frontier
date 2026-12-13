using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.UI;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Sequences
{
    /// <summary>
    /// 連携攻撃の発動前に、参加キャラクターに対して順番に渦巻きエフェクトを表示する演出シーケンスです。
    /// 各キャラクターの表示時間が COOPERATIVE_VORTEX_NEXT_START_RATE(90%)まで経過すると、
    /// 続けて次のキャラクターの表示を開始します。最後のキャラクターの表示が完了すると終了します。
    /// </summary>
    public class CooperativeVortexIntroSequence : ISequence
    {
        [Inject] private BattleRoutineController _btlRtnCtrl  = null;
        [Inject] private HierarchyBuilderBase    _hierarchyBld = null;
        [Inject] private PrefabRegistry          _prefabReg   = null;

        private readonly List<CooperativeSkillEntry> _entries;
        private readonly List<Character>             _participants;

        private int   _nextStartIndex;
        private float _elapsedSinceCurrentStart;

        public CooperativeVortexIntroSequence( List<CooperativeSkillEntry> entries )
        {
            _entries      = entries;
            _participants = entries.ConvertAll( entry => entry.Attacker );
        }

        public void Start()
        {
            _nextStartIndex           = 0;
            _elapsedSinceCurrentStart = 0f;

            ClearMoveAssistDisplays();

            // 続くCooperativeSkillSequenceの終了まで同じカメラで制御し続ける。各キャラクターへ順に向けない設定の場合は、この時点で攻撃対象や移動先まで含めて収める
            _btlRtnCtrl.GetBtlCameraCtrl.StartCooperativeCamera(
                CooperativeSkillEntry.CollectFramingPositions( _entries ),
                new[] { _participants[0].transform.position } );

            StartNext();
        }

        public bool Update()
        {
            _elapsedSinceCurrentStart += DeltaTimeProvider.DeltaTime;

            if( _nextStartIndex < _participants.Count &&
                _elapsedSinceCurrentStart >= COOPERATIVE_VORTEX_DURATION * COOPERATIVE_VORTEX_NEXT_START_RATE )
            {
                StartNext();
            }

            return _nextStartIndex >= _participants.Count && _elapsedSinceCurrentStart >= COOPERATIVE_VORTEX_DURATION;
        }

        public void End()
        {
        }

        /// <summary>
        /// 移動を伴うスキルで連携する場合に残っている、移動先のゴーストと移動経路の矢印表示を消します。
        /// ゴーストはこの後 MovingSkillActionBase.StartAction() が TileIndex を読み取るため、非表示にするだけに留めます
        /// (ゴーストは使い回すため、非表示にしても破棄されず、TileIndexは保持されます)。
        /// </summary>
        private void ClearMoveAssistDisplays()
        {
            foreach( var chara in _participants )
            {
                chara.SetGhostActive( false );
                chara.BattleLogic.ActionRangeCtrl.ClearMoveDirectionArrows();
            }
        }

        private void StartNext()
        {
            float initialScale = COOPERATIVE_VORTEX_BASE_SCALE + _nextStartIndex * COOPERATIVE_VORTEX_SCALE_STEP;
            var chara = _participants[_nextStartIndex];
            _btlRtnCtrl.BtlPresenter.ShowCooperativeVortex( chara, COOPERATIVE_VORTEX_DURATION, initialScale );
            PlayConvergingLines( chara );
            _btlRtnCtrl.GetBtlCameraCtrl.FocusCharacterForCooperativeVortex( chara );
            ++_nextStartIndex;
            _elapsedSinceCurrentStart = 0f;
        }

        /// <summary>
        /// キャラクターの足元に、中心に向かって収束する集中線パーティクルを再生します。
        /// パーティクル側の Stop Action(Destroy)により、再生完了後は自動的に破棄されます。
        /// </summary>
        private void PlayConvergingLines( Character chara )
        {
            var linesObj = _hierarchyBld.CreateGameObject( _prefabReg.CooperativeConvergingLinesPrefab, true, "CooperativeConvergingLines" );
            linesObj.transform.SetParent( chara.transform, false );
            linesObj.GetComponent<ParticleSystem>().Play();
        }
    }
}
