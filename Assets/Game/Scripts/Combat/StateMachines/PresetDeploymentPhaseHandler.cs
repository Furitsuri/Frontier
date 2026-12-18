using Frontier.StateMachine;

namespace Frontier.Battle
{
    /// <summary>
    /// プレイヤーの配置が組み立て元のデータで決まっている場合(戦闘デバッグ等)の配置フェーズです。
    /// ユーザーによる配置は行わず、開始と同時に終了します。
    /// 配置フェーズの終了に伴う処理(戦闘用UIの表示、敵の予兆を伴うスキルの予約、プレイヤーフェーズへの移行等)は、
    /// BattleRoutineControllerが通常の配置フェーズと同じ流れで行います
    /// </summary>
    public sealed class PresetDeploymentPhaseHandler : PhaseHandlerBase
    {
        public PresetDeploymentPhaseHandler( HierarchyBuilderBase hierarchyBld ) : base( hierarchyBld )
        {
        }

        // 実行するステートを持たないため、ステートの更新・開始・終了は行わない
        public override void Update() { }
        public override void FixedUpdate() { }
        public override void Enter() { }
        public override void Restart() { }
        public override void Pause() { }
        public override void Exit() { }

        /// <summary>
        /// 配置は済んでいるため、常にフェーズの終了を返します
        /// </summary>
        public override bool LateUpdate() { return true; }
    }
}
