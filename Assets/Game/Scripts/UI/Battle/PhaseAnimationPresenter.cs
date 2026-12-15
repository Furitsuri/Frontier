using Frontier.Battle;
using Frontier.Registries;
using Frontier.Sound;
using Frontier.StateMachine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// フェーズ開始時の「PLAYER TURN」「ENEMY TURN」等の演出を仲介するPresenterです。
    /// BattleRoutinePresenterが子Presenterとして保持し、PhaseAnimationStateBaseから利用されます。
    /// </summary>
    public class PhaseAnimationPresenter : PhasePresenterBase
    {
        [Inject] private PrefabRegistry _prefabReg      = null;
        [Inject] private SoundEffectPlayer _sePlayer    = null;

        private TurnType _turnType = TurnType.PLAYER_TURN;

        /// <summary>
        /// 演出に表示するターンの種類を設定します
        /// </summary>
        public void SetTurnType( TurnType turnType )
        {
            _turnType = turnType;
            _uiSystem.BattleUi.SetTurnType( turnType );
        }

        /// <summary>
        /// フェーズ開始演出のアニメーションを開始します
        /// </summary>
        public void StartPhaseAnim()
        {
            _uiSystem.BattleUi.StartAnimPhaseUI();
            _sePlayer.Play( GetPhaseStartSe() );   // 効果音は帯が入る・止まる・抜ける動き(PhaseUI.controller)に合わせて作られている
        }

        /// <summary>
        /// フェーズ開始演出のアニメーションが再生中かどうかを取得します
        /// </summary>
        public bool IsPlayingPhaseAnim()
        {
            return _uiSystem.BattleUi.IsPlayingPhaseUI();
        }

        /// <summary>
        /// 演出に表示するターンの種類に応じた効果音を取得します
        /// </summary>
        private SoundEffectData GetPhaseStartSe()
        {
            switch( _turnType )
            {
                case TurnType.PLAYER_TURN:  return _prefabReg?.PlayerPhaseStartSe;
                case TurnType.ENEMY_TURN:   return _prefabReg?.EnemyPhaseStartSe;
                default:                    return null;
            }
        }
    }
}
