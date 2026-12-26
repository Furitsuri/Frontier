using Frontier.Entities;
using UnityEngine;

namespace Frontier.Battle
{
    public class PlWaitState : PlPhaseStateBase
    {
        public override void Init( object context )
        {
            base.Init( context);

            // 選択している味方の行動をすべて終了
            _plOwner.BattleParams.TmpParam.EndAction();
            // コマンド履歴もすべてクリア
            _plOwner.ClearCommandHistory();
            // 更新せずに終了
            Back();
        }

        // 何もしない( base.OnActivatedを呼ばない )
        protected override void OnActivated() { }

        /// <summary>
        /// 操作対象の味方を設定します
        /// </summary>
        protected override void AdaptSelectAlly()
        {
            // グリッドカーソルで選択中の味方を取得
            var selectCharacter = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            _plOwner            = _btlRtnCtrl.BtlCharaCdr.GetAlly( selectCharacter.GetCharacterKey() );
            NullCheck.AssertNotNull( _plOwner, nameof( _plOwner ) );
        }
    }
}