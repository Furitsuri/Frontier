using System;
using System.Collections.Generic;
using Frontier.Battle;
using Frontier.Combat;
using Frontier.Stage;
using Frontier.UI;
using UnityEngine;

namespace Frontier.Entities
{
    public static class PartOfRangeTargetingRange
    {
        static public void AcceptDirection( TargetingRangeContext context, Direction dir, bool isWithMove, ref int currentRange, int maxRange )
        {
            // 入力の方向を、カメラの角度に応じたステージ上の方向へ変換してからカーソルを動かす
            context.StageCtrl.OperateGridCursor( context.StageCtrl.ConvertDirectionDependOnCameraAngle( dir ) );

            var actionRangeCtrl     = context.Owner.BattleLogic.ActionRangeCtrl;
            var targetingRangeIndex = context.StageCtrl.GetCurrentGridIndex();

            // ターゲット指定中のグリッドが攻撃可能なタイルを指していない場合は、ターゲットキャラクターを再設定せずに処理を終了する
            if( !actionRangeCtrl.ActionableTileData.AttackableTileMap.ContainsKey( targetingRangeIndex ) )
            {
                // RefreshTargetableRangeが呼ばれないため、古いターゲット情報をここで明示的にクリアする
                actionRangeCtrl.ActionableTileData.ClearAttackTargetTileIndicies();
                return;
            }

            actionRangeCtrl.RefreshTargetableRange( TargetingMode.PART_OF_RANGE, false, isWithMove, targetingRangeIndex, currentRange );
        }

        static public void RefreshTargetableRange( TargetingRangeContext context, bool isFirstRefresh, bool isWithMove, int tileIndex, int currentRange, ActionableTileData actionableTileData )
        {
            if( isFirstRefresh )
            {
                foreach( var attackableMap in actionableTileData.AttackableTileMap )
                {
                    if( Methods.HasAnyFlag( attackableMap.Value.Flag, TileBitFlag.ATTACKABLE_TARGET_EXIST ) )
                    {
                        actionableTileData.AddAttackTargetTileIndex( attackableMap.Key );
                    }
                }

                // スキル使用者から見て直線状の敵を優先し、いない場合は最も近い敵をターゲットにする
                var targetCharacter = context.BtlRtnCtrl.BtlCharaCdr.GetNearestLineOfSightCharacter( context.Owner, context.Owner.BattleLogic.ActionRangeCtrl.GetAttackTargetCharacterKeys() );
                if( null == targetCharacter )
                {
                    targetCharacter = context.BtlRtnCtrl.BtlCharaCdr.GetNearestCharacter( context.Owner, context.Owner.BattleLogic.ActionRangeCtrl.GetAttackTargetCharacterKeys() );
                }
                Debug.Assert( targetCharacter != null, "攻撃可能なグリッドが存在する場合、必ずターゲットキャラクターが存在するはずですが、nullが返されました。" );
                context.StageCtrl.ApplyTargetCursor2CharacterTile( false, targetCharacter );
                context.StageCtrl.ApplyGridCursor2CharacterTile( targetCharacter );
                tileIndex = context.StageCtrl.GetCurrentGridIndex();

                actionableTileData.ClearAttackTargetTileIndicies();
            }

            // 効果の対象とする勢力(回復等は自軍)は、使用するスキルの範囲計算ルールに従う
            context.StageCtrl.TileDataHdlr().BeginExpandTargetableTilesWithPartOfRange( tileIndex, currentRange, context.Owner.GetCharacterTag(), actionableTileData, context.Rules.TargetFaction );
        }

        static private bool IsExistOpponent( TileDynamicData tileDynamicData, CHARACTER_TAG ownerTag )
        {
            return tileDynamicData.CharaKey.IsValid() && BattleLogicBase.IsOpponentFaction[( int ) ownerTag]( tileDynamicData.CharaKey.CharacterTag );
        }

        static public void RefreshFocusTarget( TargetingRangeContext context, bool isMovingSkill, ref List<CharacterKey> attackTargetCharaKeys, ref Character targetCharacter )
        {
            var actionRangeCtrl     = context.Owner.BattleLogic.ActionRangeCtrl;
            attackTargetCharaKeys   = actionRangeCtrl.GetAttackTargetCharacterKeys();

            // 攻撃可能なキャラクターが攻撃対象範囲に居る場合、ターゲット選択時グリッドカーソルをそのキャラクターに合わせる
            if( 0 < attackTargetCharaKeys.Count )
            {
                if( null == targetCharacter )
                {
                    targetCharacter = context.BtlRtnCtrl.BtlCharaCdr.GetNearestCharacter( context.Owner, attackTargetCharaKeys );
                    Debug.Assert( targetCharacter != null, "攻撃可能なグリッドが存在する場合、必ずターゲットキャラクターが存在するはずですが、nullが返されました。" );
                    context.StageCtrl.ApplyTargetCursor2CharacterTile( false, targetCharacter );
                }
                else if( attackTargetCharaKeys.Contains( targetCharacter.GetCharacterKey() ) )
                {
                    context.StageCtrl.ApplyTargetCursor2CharacterTile( false, targetCharacter );
                }
                else
                {
                    targetCharacter = context.BtlRtnCtrl.BtlCharaCdr.GetCharacter( attackTargetCharaKeys[0] );
                    context.StageCtrl.ApplyTargetCursor2CharacterTile( false, targetCharacter );
                }

                FaceFocusedTarget( context, targetCharacter );
            }
            else
            {
                // ターゲットに出来る敵がいないため、ターゲットカーソルを非表示にする
                targetCharacter = null;
                context.StageCtrl.SetActiveTargetCursor( false );
            }

            context.Presenter.SetActiveActionResultExpect( targetCharacter != null, ParameterWindowType.Left );
        }

        /// <summary>
        /// 使用者を、フォーカス中の対象の方へ向き直らせます。
        /// 対象は複数となり得るため、通常攻撃とは異なり、対象側の向きは変えません(敵が使用する場合と同様)
        /// </summary>
        static public void FaceFocusedTarget( TargetingRangeContext context, Character targetCharacter )
        {
            CharacterFacing.FaceCharacter( context.Owner, targetCharacter, context.StageCtrl );
        }

		static public bool TryAdjustRange( TargetingRangeContext context, int step, ref int currentRange, int maxRange, bool isMovingSkill, ref List<CharacterKey> attackTargets, ref Character targetCharacter )
        {
            return false;
        }
    }
}
