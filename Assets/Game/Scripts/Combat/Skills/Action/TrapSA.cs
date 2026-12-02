using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 罠(布石)を指定のタイルに仕掛けるスキルの実行処理です。
    /// 使用者は罠の方へ向き直ってSET_TRAPのモーションを再生し、仕掛けるタイルにエフェクト(PrefabRegistry.TrapSetEffectPrefab)を再生します。
    /// エフェクト内に設定された EffectEventID.APPLY_EFFECT のタイミングで、罠を設置します(GroundworkRegistry.Place)。
    /// モーション・エフェクトが用意されていない場合は、それぞれ再生を省きます(エフェクトが無ければ即座に設置します)。
    /// </summary>
    public class TrapSA : PartOfRangeSABase
    {
        [Inject] private GroundworkRegistry _groundworkRegistry = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        private readonly int _trapTileIndex;   // 罠を仕掛けるタイル(対象選択で決定された範囲の中心)

        protected override AnimDatas.AnimeConditionsTag UseMotionTag => AnimDatas.AnimeConditionsTag.SET_TRAP;

        [Inject]
        public TrapSA( Character owner, List<CharacterKey> targetCharaKeys, int centerTileIndex, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            Debug.Assert( 0 <= centerTileIndex, "罠を仕掛けるタイルが指定されていません。" );

            _skillID        = ActiveSkillID.TRAP;
            _trapTileIndex  = centerTileIndex;
        }

        protected override void BeginEffect()
        {
            CharacterFacing.FaceTile( _owner, _trapTileIndex, _stageCtrl );

            var position = _stageCtrl.GetTileStaticData( _trapTileIndex ).CharaStandPos;
            PlayTimelineEffect( _prefabReg?.TrapSetEffectPrefab, null, position, () => _groundworkRegistry.Place( _owner, _skillID, _trapTileIndex ) );
        }

        protected override bool IsEffectFinished() => IsAllTimelineEffectsFinished();
    }
}
