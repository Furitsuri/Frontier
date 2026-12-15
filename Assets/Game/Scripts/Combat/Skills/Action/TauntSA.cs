using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Sound;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲内の敵を挑発状態(StatusEffect.TAUNTED)にするスキルの実行処理です。
    /// 挑発状態の敵は、使用者しか攻撃対象にしなくなります(StatusEffectRegistry.FindTaunter参照)。効果時間はスキルデータのDurationです。
    /// 魔法スキルと同様に、使用者は共通のモーション(CAST)を再生し、モーション内の発動タイミング(MagicSABase参照)で
    /// 対象ごとにエフェクト(PrefabRegistry.TauntEffectPrefab)を再生します。
    /// エフェクト内に設定された EffectEventID.APPLY_EFFECT のタイミングで、挑発状態を付与します。
    /// </summary>
    public class TauntSA : MagicSABase
    {
        [Inject] private StatusEffectRegistry _statusEffectReg = null;
        [Inject] private PrefabRegistry _prefabReg              = null;
        [Inject] private SoundEffectPlayer _sePlayer            = null;

        [Inject]
        public TauntSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            _skillID = ActiveSkillID.TAUNT;
        }

        protected override void OnCast()
        {
            int turns = ActiveSkillsData.data[( int ) _skillID].Duration;

            _sePlayer.Play( _prefabReg?.TauntSe );

            foreach( var target in _targetCharacters )
            {
                PlayTimelineEffect( _prefabReg?.TauntEffectPrefab, target.transform, Vector3.zero, () => _statusEffectReg.Apply( target, StatusEffect.TAUNTED, _owner, turns ) );
            }
        }

        protected override bool IsCastEffectFinished() => IsAllTimelineEffectsFinished();
    }
}
