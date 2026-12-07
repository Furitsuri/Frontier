using Frontier.Entities;
using Frontier.UI;
using System.Collections.Generic;

namespace Frontier.Battle
{
    /// <summary>
    /// NPCが行動(通常攻撃・スキルによる攻撃・回復等)を実行する直前の流れを共通化した、行動ステートの基底クラスです。
    ///
    /// 実行前の流れ:
    ///   ・プレイヤーが介入する手立てがある場合(攻撃対象のプレイヤーが防御スキルを使用出来る等)は、介入の操作(防御スキルの選択等)へ移り、
    ///     その操作を終えた時点で実行します。
    ///   ・介入する手立てが無い場合は、パラメータウィンドウを表示せず、確認の入力も待たずに、向き直り等の準備が整った時点で実行します。
    /// 派生クラスは、Init内で範囲等の表示を終えた後にBeginActionConfirmを呼び、Update内でUpdateActionConfirmの結果に従って介入の操作または実行を行います。
    /// </summary>
    public abstract class NpcActionStateBase : UnitPhaseState
    {
        /// <summary>
        /// 実行前の確認の進行結果です
        /// </summary>
        protected enum ActionConfirmResult
        {
            WAITING,                // 表示中・準備中のため待機する
            REQUEST_INTERVENTION,   // プレイヤーの介入の操作へ移る
            EXECUTE,                // 行動を実行する
        }

        private bool _canPlayerIntervene = false;

        /// <summary>
        /// NPCの行動に介入する手立てがあるプレイヤーを求めます。
        /// 現状、介入の手立ては「攻撃を受けるプレイヤーが防御スキルを使用する」のみです。
        /// 事前にEmDefenceSkillSelectState.RefreshDefenceUseableSkillFlagsで、攻撃の種類に応じた防御スキルの使用可否を更新しておく必要があります
        /// </summary>
        /// <param name="targets">行動の対象</param>
        /// <returns>介入の手立てがあるプレイヤー(対象の並び順)</returns>
        static protected List<Player> CollectInterveningPlayers( IEnumerable<Character> targets )
        {
            var players = new List<Player>();
            foreach( var target in targets )
            {
                if( target is Player defender && !players.Contains( defender ) && EmDefenceSkillSelectState.HasUseableDefenceSkill( defender ) )
                {
                    players.Add( defender );
                }
            }

            return players;
        }

        /// <summary>
        /// 実行前の確認を開始し、行動の内容をパラメータウィンドウに表示します。範囲等の表示を終えた時点で呼び出してください。
        /// パラメータウィンドウは介入の手立てがある場合のみ表示します。無い場合は、行動するキャラクター自身(右)の表示も閉じます
        /// (右はEmSelectStateが行動の開始時に表示し、行動の終了時に閉じます)
        /// </summary>
        /// <param name="canPlayerIntervene">プレイヤーが介入する手立てがあるか(CollectInterveningPlayersで1人以上見つかったか)</param>
        /// <param name="mainTarget">主となる行動の対象。いない場合はnull</param>
        protected void BeginActionConfirm( bool canPlayerIntervene, Character mainTarget )
        {
            _canPlayerIntervene = canPlayerIntervene;

            if( canPlayerIntervene && null != mainTarget )
            {
                ShowParameterWindow( ParameterWindowType.Left, mainTarget );
                _presenter.SetActiveActionResultExpect( true, ParameterWindowType.Right );
            }
            else
            {
                CloseParameterWindow( ParameterWindowType.Left );
                _presenter.SetActiveActionResultExpect( false, ParameterWindowType.Right );
                if( !canPlayerIntervene ) { CloseParameterWindow( ParameterWindowType.Right ); }
            }
        }

        /// <summary>
        /// 実行前の確認を進めます
        /// </summary>
        /// <param name="isReady">実行の準備(向き直り等)が整っているか</param>
        /// <returns>確認の進行結果</returns>
        protected ActionConfirmResult UpdateActionConfirm( bool isReady )
        {
            if( !isReady ) { return ActionConfirmResult.WAITING; }

            return _canPlayerIntervene ? ActionConfirmResult.REQUEST_INTERVENTION : ActionConfirmResult.EXECUTE;
        }
    }
}
