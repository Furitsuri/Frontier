using Frontier.Combat;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;

namespace Frontier.Battle
{
    /// <summary>
    /// 予約されたスキルアクションを実行する直前に必要な、攻撃者への復元処理をまとめたヘルパーです。
    /// PlSkillActionToTargetState(連携実行)・PlSelectReservedActionState(即時実行)・
    /// PlConfirmReservedActionsState(ターン終了時一括実行)の3箇所で共通して使用します。
    /// </summary>
    public static class ReservedSkillActionApplier
    {
        /// <summary>
        /// 予約データを攻撃者に適用します(ゴーストへの着地先の設定、使用ONのスキル(効果・ゲージ消費量)の適用、
        /// キュー状態解除、ゲージ消費、自己バフ登録)。対象キャラクターを解決して返します。
        /// </summary>
        /// <param name="isCooperative">連携として実行するか。連携の場合のみ、上乗せ分(CooperativeSkillRules.GetSurcharge)のゲージも消費します
        ///                             (予約時点では上乗せ分を消費せず確保のみとしているため、単独で実行される場合は消費しない)</param>
        public static Character Apply( SkillActionReservationData data, Character attacker, StageController stageCtrl, BattleCharacterCoordinator btlCharaCdr, bool isCooperative )
        {
            // ゴーストを使用するスキル（ダッシュ斬りなど）は、ゴーストの位置を着地先として移動するため、予約時の着地先を設定し直す
            // (表示はしない。予約の確定時に非表示にしたゴーストを、実行時まで非表示のまま用いる)
            if( data.GhostTileIndex >= 0 )
            {
                var ghost = attacker.GetGhostObject();
                ghost.TileIndex          = data.GhostTileIndex;
                ghost.transform.position = stageCtrl.GetTileStaticData( data.GhostTileIndex ).CharaStandPos;
            }

            // 予約時に実データから取り除いた使用ONのスキルを、予約データから適用し直す(スキルの効果・ゲージ消費量も併せて適用される)
            ToggleReservedSkills( data, attacker );
            attacker.BattleParams.TmpParam.IsSkillQueued = false;

            // 予約時に表示した範囲と、移動を伴うスキルの経路の表示(矢印・点の軌跡)は、実行が決まった時点で不要になるため消去する
            attacker.BattleLogic.ActionRangeCtrl.ActionableRangeRdr.ClearTileMeshesByType( TileMapType.QUEUED );
            attacker.BattleLogic.ActionRangeCtrl.ClearMoveDirectionArrows();
            attacker.BattleLogic.ConsumeSkillGaugeForSkill();
            if( isCooperative ) { attacker.BattleLogic.ConsumeCooperativeSurcharge(); }

            var target = data.FocusedTargetCharaKey.IsValid()
                ? btlCharaCdr.GetCharacter( data.FocusedTargetCharaKey )
                : null;
            if( target != null ) { target.BattleLogic.ConsumeSkillGauge(); }

            if( attacker.BattleLogic.RegistSelfBuffSequences() )
            {
                attacker.RefreshUseableSkillFlags( SituationType.OWN_PHASE, UseableSkillScope.COMBAT_MODIFIER );
            }

            return target;
        }

        /// <summary>
        /// 予約時に使用ONだったスキルを、攻撃者に適用し直します(既に使用ONのスキルは除く)
        /// </summary>
        /// <returns>使用ONにしたスキルの装備枠</returns>
        public static List<int> ToggleReservedSkills( SkillActionReservationData data, Character attacker )
        {
            var slots = new List<int>();
            for( int i = 0; i < data.AttackerSkillsToggledON.Length; ++i )
            {
                if( !data.AttackerSkillsToggledON[i] || attacker.BattleParams.TmpParam.IsSkillsToggledON[i] ) { continue; }

                attacker.BattleLogic.ToggleEquipSkill( i );
                slots.Add( i );
            }

            return slots;
        }
    }
}
