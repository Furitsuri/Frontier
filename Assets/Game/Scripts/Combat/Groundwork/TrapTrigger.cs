using Frontier.Entities;
using System;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// キャラクターが罠を踏んだ際のダメージの適用と、それによって倒れた場合の死亡演出の完了待ちを行います。
    /// 罠を踏み得る行動(歩行・移動スキルの着地)のステートがそれぞれ保持して使用します。
    /// </summary>
    public class TrapTrigger
    {
        [Inject] private GroundworkRegistry _registry        = null;
        [Inject] private BattleRoutineController _btlRtnCtrl = null;

        private const float DAMAGE_DISPLAY_TIME = 1f;

        private CharacterKey _dyingKey;
        private float _elapsedTime = 0f;

        /// <summary>
        /// 罠によって倒れたか(一度倒れた後は、Resetを呼ぶまでtrueのままです)
        /// </summary>
        public bool IsDying { get; private set; } = false;

        public void Reset()
        {
            IsDying         = false;
            _elapsedTime    = 0f;
        }

        /// <summary>
        /// キャラクターが現在のタイルで罠を踏んでいる場合、ダメージを与えます。移動は止めません(倒れた場合を除く)
        /// </summary>
        /// <returns>罠のダメージで倒れたか否か</returns>
        public bool TryTrigger( Character target, BattleRoutinePresenter presenter )
        {
            if( IsDying || !_registry.TryTriggerTrap( target, out int damage ) ) { return false; }

            // ダメージ表示は予測値を参照するため、表示の間だけ設定する
            var tmpParam = target.BattleParams.TmpParam;
            tmpParam.SetExpectedHpChange( -damage, -damage );
            presenter.ShowDamageOnCharacter( target, DAMAGE_DISPLAY_TIME );
            tmpParam.SetExpectedHpChange( 0, 0 );

            target.GetStatusRef.CurHP = Math.Max( target.GetStatusRef.CurHP - damage, 0 );
            if( 0 < target.GetStatusRef.CurHP ) { return false; }

            IsDying         = true;
            _elapsedTime    = 0f;
            _dyingKey       = target.GetCharacterKey();
            target.BattleLogic.ForcedStopMoving();
            target.AnimCtrl.SetAnimator( AnimDatas.AnimeConditionsTag.DIE );

            return true;
        }

        /// <summary>
        /// 死亡演出の完了を待ちます
        /// </summary>
        /// <returns>完了したか(死亡が通知され、キャラクターの一覧から除かれたか)</returns>
        public bool UpdateDying()
        {
            if( _btlRtnCtrl.BtlCharaCdr.GetCharacter( _dyingKey ) == null ) { return true; }

            // 死亡アニメーションのイベントを検知出来ない場合に、進行が止まらないようにする
            _elapsedTime += DeltaTimeProvider.DeltaTime;
            if( Constants.DIE_ANIMATION_WAIT_TIMEOUT <= _elapsedTime )
            {
                _btlRtnCtrl.BtlCharaCdr.NotifyCharacterDied( _dyingKey );
            }

            return false;
        }
    }
}
