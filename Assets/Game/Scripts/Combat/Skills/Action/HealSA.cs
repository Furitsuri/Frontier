using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Sound;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲内の自軍(使用者自身を含む)のHPを回復するスキルの実行処理です。
    /// 回復量はスキルデータのHealAmount(汎用パラメータ1)で、最大HPを超えては回復しません。
    /// 対象ごとに回復エフェクト(PrefabRegistry.HealEffectPrefab)を再生し、エフェクト内に設定された
    /// EffectEventID.APPLY_EFFECT のタイミングで回復を適用・回復量を表示します(タイミングはエフェクトのTimeline上のEffectEventMarkerで調整)。
    /// 魔法スキルのため、使用者は魔法共通のモーション(CAST)を再生し、モーション内の発動タイミング(MagicSABase参照)でエフェクトの再生を開始します
    /// (Animatorに無いキャラクターは再生せず、即座に発動します)。
    /// </summary>
    public class HealSA : MagicSABase
    {
        private enum HealSAState
        {
            WAIT_EFFECT,
            WAIT_END,
            END,
        }

        [Inject] private PrefabRegistry _prefabReg = null;
        [Inject] private SoundEffectPlayer _sePlayer = null;

        private HealSAState _state;
        private float _elapsedTime;

        [Inject]
        public HealSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            _skillID = ActiveSkillID.HEAL;
        }

        protected override void BeginCasting()
        {
            // 回復量を予測値として設定する
            // MEMO : 実行時点では使用したスキルのフラグが「使用中(ON)」から「使用済み」へ移っており、
            //        使用中のスキルから効果を判断する予測(BattleCharacterCoordinator.ApplyDamageExpect)ではダメージとして扱われてしまうため、
            //        このスキル自身の回復量から直接求める
            foreach( var target in _targetCharacters )
            {
                int heal = HealForecaster.Forecast( _owner, target, _skillID );
                target.BattleParams.TmpParam.SetExpectedHpChange( heal, heal );
            }
        }

        protected override void OnCast()
        {
            // HPが全快の対象など、実際には回復しない対象にはエフェクトを再生しない(回復量が0のため適用・表示も不要)
            bool isAnyHealed = false;
            foreach( var target in _targetCharacters )
            {
                if( target.BattleParams.TmpParam.ExpectedHpChange <= 0 ) { continue; }

                PlayTimelineEffect( _prefabReg?.HealEffectPrefab, target.transform, Vector3.zero, () => ApplyHealToTarget( target ) );
                isAnyHealed = true;
            }
            // エフェクトと同様、実際に回復する対象がいない場合は鳴らさない(対象が複数でも1度だけ鳴らす)
            if( isAnyHealed ) { _sePlayer.Play( _prefabReg?.HealCastSe ); }

            _elapsedTime    = 0f;
            _state          = HealSAState.WAIT_EFFECT;
        }

        protected override void UpdateCastEffect()
        {
            _elapsedTime += DeltaTimeProvider.DeltaTime;

            switch( _state )
            {
                case HealSAState.WAIT_EFFECT:
                    // 回復の適用はエフェクトのイベントから行われるため、ここでは全エフェクトの再生完了のみを待つ
                    if( IsAllTimelineEffectsFinished() )
                    {
                        _elapsedTime    = 0f;
                        _state          = HealSAState.WAIT_END;
                    }
                    break;
                case HealSAState.WAIT_END:
                    if( HEAL_SKILL_END_WAIT_TIME <= _elapsedTime )
                    {
                        _state = HealSAState.END;
                    }
                    break;
                case HealSAState.END:
                    break;
            }
        }

        protected override bool IsCastEffectFinished()
        {
            return _state == HealSAState.END;
        }

        /// <summary>
        /// 対象のHPを回復し、回復量を表示します(被弾モーション等は再生しません)
        /// </summary>
        private void ApplyHealToTarget( Character target )
        {
            // MEMO : Statusは構造体のため、参照で受け取らないと複製に対する変更となり反映されない
            ref var status  = ref target.GetStatusRef;
            status.CurHP    = Mathf.Min( status.CurHP + target.BattleParams.TmpParam.ExpectedHpChange, status.MaxHP );

            _sePlayer.Play( _prefabReg?.HealApplySe );   // 同一フレームに複数の対象へ適用された場合も、SoundEffectPlayerが1度にまとめる
            _presenter.ShowHealOnCharacter( target, 1f );
        }
    }
}
