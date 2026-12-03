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
    /// 範囲内の敵を挑発状態(StatusEffect.TAUNTED)にするスキルの実行処理です。
    /// 挑発状態の敵は、使用者しか攻撃対象にしなくなります(StatusEffectRegistry.FindTaunter参照)。効果時間はスキルデータのDurationです。
    /// 使用者はCASTのモーションを再生し、対象ごとにエフェクト(PrefabRegistry.TauntEffectPrefab)を再生します。
    /// エフェクト内に設定された EffectEventID.APPLY_EFFECT のタイミングで、挑発状態を付与します。
    /// </summary>
    public class TauntSA : PartOfRangeSABase
    {
        [Inject] private StatusEffectRegistry _statusEffectReg = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        protected override AnimDatas.AnimeConditionsTag UseMotionTag => AnimDatas.AnimeConditionsTag.CAST;

        [Inject]
        public TauntSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            _skillID = ActiveSkillID.TAUNT;
        }

        protected override void BeginEffect()
        {
            int turns = ActiveSkillsData.data[( int ) _skillID].Duration;

            foreach( var target in _targetCharacters )
            {
                PlayTimelineEffect( _prefabReg?.TauntEffectPrefab, target.transform, Vector3.zero, () => _statusEffectReg.Apply( target, StatusEffect.TAUNTED, _owner, turns ) );
            }
        }

        protected override bool IsEffectFinished() => IsAllTimelineEffectsFinished();
    }
}
