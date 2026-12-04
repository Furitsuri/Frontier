using Frontier.Battle;
using Frontier.Entities;
using Frontier.StateMachine;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// 頭上のHPゲージに、キャラクターに付与されている状態異常のアイコンを表示するPresenterです。
    /// 付与中の状態異常(StatusEffectRegistry)が変化する度に、全キャラクターの表示するアイコンを決め直してHPゲージへ指示します。
    /// 状態異常はシーケンス中(戦闘ルーチンの一時停止中)にも付与されるため、毎フレームの更新ではなく変化の通知を契機に更新します。
    /// </summary>
    public class StatusEffectIconPresenter : PhasePresenterBase
    {
        [Inject] private StatusEffectRegistry _statusEffectReg = null;

        private readonly List<StatusEffect> _effects    = new List<StatusEffect>();
        private readonly List<Sprite> _icons            = new List<Sprite>();

        public void Setup()
        {
            _statusEffectReg.OnChanged += Refresh;
        }

        /// <summary>
        /// 全キャラクターのHPゲージの状態異常のアイコンを更新します
        /// </summary>
        private void Refresh()
        {
            var config = StatusEffectIconConfig.Load();
            if( config == null ) { return; }

            var hpGauges = _uiSystem.BattleUi.HpGauges;
            foreach( var chara in hpGauges.GetDisplayedCharacters() )
            {
                _effects.Clear();
                _icons.Clear();
                _statusEffectReg.CollectEffects( chara, _effects );
                config.CollectIcons( _effects, _icons );

                hpGauges.SetStatusEffectIcons( chara, _icons, config.SwitchInterval );
            }
        }
    }
}
