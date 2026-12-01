using Frontier.Combat;
using Frontier.Entities;
using Frontier.UI;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Battle
{
    public class EmMoveState : UnitPhaseState
    {
        private enum EmMovePhase
        {
            EM_MOVE_WAIT = 0,
            EM_MOVE_EXECUTE,
            EM_MOVE_DYING,  // 罠によって倒れ、死亡演出の完了を待っている
            EM_MOVE_END,
        }

        private EmMovePhase _Phase = EmMovePhase.EM_MOVE_WAIT;
        private float _moveWaitTimer = 0f;
        private Enemy _emOwner;
        private int _lastTileIndex = -1;    // 直前のタイル(タイルを移る度に罠を踏んだかを判定するために用いる)

        [Inject] private TrapTrigger _trapTrigger = null;

        /// <summary>
        /// 初期化します
        /// MEMO : 移動する経路自体は既にEmSelectStateで決定済みの想定で設計されています。
        ///        そのため、行動範囲の計算やその表示についてはEmSelectState内のタイミングで行われています。
        ///        理由としては、EmMoveStateの初期化時点でどこに移動するか(引いては何を行うか)を決定していては遅いためです。
        /// </summary>
        public override void Init( object context )
        {
            base.Init( context );

            _moveWaitTimer = 0f;    // 移動開始までの待機時間をリセット

            // 手番の敵(EmSelectStateから渡される)の情報を取得して移動範囲を表示
            _emOwner = context as Enemy;
            Debug.Assert( _emOwner != null );
            _lastTileIndex = _emOwner.BattleParams.TmpParam.CurrentTileIndex;
            _trapTrigger.Reset();
            var param = _emOwner.GetStatusRef;
            var path = _emOwner.BattleLogic.ActionRangeCtrl.MovePathHdlr.ProposedMovePath;

            // 移動目標地点が、現在地点であった場合は即時終了
            if( path.Count <= 0 )
            {
                _Phase = EmMovePhase.EM_MOVE_END;
            }
            // 移動前処理
            else
            {
                var currentTileIndex = _emOwner.BattleParams.TmpParam.CurrentTileIndex;

                _stageCtrl.SetActiveGridCursor( true );                                                     // 選択グリッドを表示
                _emOwner.BattleLogic.ActionRangeCtrl.PlaceMoveDirectionArrows( currentTileIndex, path );    // 移動方向を矢印で表示

                _Phase = EmMovePhase.EM_MOVE_WAIT;
            }
        }

        public override bool Update()
        {
            switch( _Phase )
            {
                case EmMovePhase.EM_MOVE_WAIT:
                    _moveWaitTimer += DeltaTimeProvider.DeltaTime;
                    if( ENEMY_SHOW_MOVE_RANGE_TIME <= _moveWaitTimer )
                    {
                        _stageCtrl.SetActiveGridCursor( false );  // 選択グリッドを一時非表示

                        // 決定済みの経路に沿って歩き始めるよう指示する(歩行そのものは戦闘ロジックの更新で進む)
                        _emOwner.BattleLogic.StartWalk();
                        _Phase = EmMovePhase.EM_MOVE_EXECUTE;
                    }
                    break;
                case EmMovePhase.EM_MOVE_EXECUTE:
                    // 新たなタイルに入った場合は、罠を踏んだかを判定する。
                    // 移動は止めないが、倒れた場合は破棄される前に後始末を行い、死亡演出の完了を待つ
                    int tileIndex = _emOwner.BattleParams.TmpParam.CurrentTileIndex;
                    if( tileIndex != _lastTileIndex )
                    {
                        _lastTileIndex = tileIndex;
                        if( _trapTrigger.TryTrigger( _emOwner, _presenter ) )
                        {
                            CloseParameterWindow( ParameterWindowType.Right );
                            CleanupState();
                            _Phase = EmMovePhase.EM_MOVE_DYING;
                            break;
                        }
                    }

                    // 経路の終点への到着を待つ
                    if( _emOwner.BattleLogic.IsWalkArrived )
                    {
                        _emOwner.BattleLogic.StopWalk();
                        _Phase = EmMovePhase.EM_MOVE_END;
                    }
                    break;
                case EmMovePhase.EM_MOVE_DYING:
                    if( !_trapTrigger.UpdateDying() ) { break; }

                    Back();

                    return true;
                case EmMovePhase.EM_MOVE_END:
                    _emOwner.BattleParams.TmpParam.SetEndCommandStatus( COMMAND_TAG.MOVE, true );   // 移動したキャラクターの移動コマンドを選択不可にする
                    Back(); // コマンド選択に戻る

                    return true;
            }

            return false;
        }

        public override object ExitState()
        {
            // 罠によって倒れた場合は、倒れた時点で後始末を済ませている
            if( !_trapTrigger.IsDying ) { CleanupState(); }

            return base.ExitState();
        }

        private void CleanupState()
        {
            _stageCtrl.ApplyGridCursor2CharacterTile( _emOwner );                               // 敵の位置に選択グリッドを合わせる
            _stageCtrl.SetActiveGridCursor( true );                                             // 選択グリッドを表示
            _emOwner.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesAllType();   // タイルメッシュの描画をクリア
            _emOwner.BattleLogic.ActionRangeCtrl.ClearMoveDirectionArrows();                    // 移動方向の矢印をクリア
        }
    }
}