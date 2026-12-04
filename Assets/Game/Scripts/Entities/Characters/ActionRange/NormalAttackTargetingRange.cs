using System.Collections.Generic;
using Frontier.Battle;
using Frontier.Combat;
using Frontier.Stage;
using Frontier.UI;

namespace Frontier.Entities
{
    public static class NormalAttackTargetingRange
    {
        /// <summary>
        /// 方向入力を受け、攻撃可能範囲内の候補の間で攻撃対象(ターゲットカーソル)を切り替えます。
        /// 向きや攻撃可能範囲は変えません(向き直りは、切り替え後のRefreshFocusTargetで対象へ向けて行います)。
        /// 通常攻撃(PlAttackState)と、対象の選び方が通常攻撃と同じスキル(SkillTargetSelector)の双方から呼び出されます。
        /// </summary>
        /// <param name="dir">方向入力(カメラの角度による変換を行わない、入力そのままの方向)</param>
        /// <returns>攻撃対象を切り替えたか</returns>
        static public bool TrySwitchTarget( TargetingRangeContext context, Direction dir )
        {
            return context.StageCtrl.OperateTargetSelect( dir );
        }

        /// <summary>
        /// SkillTargetSelectorの方向入力の受け口です。TrySwitchTargetを参照してください。
        /// </summary>
        static public void AcceptDirection( TargetingRangeContext context, Direction dir, bool isWithMove, ref int currentRange, int maxRange )
        {
            TrySwitchTarget( context, dir );
        }

        static public void RefreshTargetableRange( TargetingRangeContext context, bool isFirstRefresh, bool isWithMove, int tileIndex, int currentRange, ActionableTileData actionableTileData )
        {
            foreach( var attackableMap in actionableTileData.AttackableTileMap )
            {
                if( Methods.HasAnyFlag( attackableMap.Value.Flag, TileBitFlag.ATTACKABLE_TARGET_EXIST ) )
                {
                    actionableTileData.AddAttackTargetTileIndex( attackableMap.Key );
                }
            }

            if( isFirstRefresh && 0 < actionableTileData.RefAttackTargetTileIndicies.Count )
            {
                var attackTargetKeys = context.Owner.BattleLogic.ActionRangeCtrl.GetAttackTargetCharacterKeys();
                var target = context.BtlRtnCtrl.BtlCharaCdr.GetNearestLineOfSightCharacter( context.Owner, attackTargetKeys );
                if( null == target ) { target = context.BtlRtnCtrl.BtlCharaCdr.GetNearestCharacter( context.Owner, attackTargetKeys ); }
                context.StageCtrl.ApplyTargetCursor2CharacterTile( true, target );
            }
        }

        static public void RefreshFocusTarget( TargetingRangeContext context, bool isMovingSkill, ref List<CharacterKey> attackTargetCharaKeys, ref Character targetCharacter )
        {
            var prevTargetCharacter = targetCharacter;
            targetCharacter         = context.BtlRtnCtrl.BtlCharaCdr.GetTargetCharacter();

            // 通常攻撃と同じ選び方では、攻撃可能範囲内のキャラクターは選択の候補であり、攻撃するのは選択中の1体のみとなる
            // (候補の数は ActionableTileData.RefAttackTargetTileIndicies から求める)
            attackTargetCharaKeys = new List<CharacterKey>( 1 );
            if( targetCharacter != null ) { attackTargetCharaKeys.Add( targetCharacter.GetCharacterKey() ); }

            if( prevTargetCharacter == targetCharacter ) { return; }

            var layerMaskIndex = BattleRoutinePresenter.GetLayerMaskIndexFromWinType( ParameterWindowType.Right );
            context.Presenter.CharaParamView( ParameterWindowType.Right ).AssignCharacter( targetCharacter, layerMaskIndex );

            if( null != prevTargetCharacter )
            {
                prevTargetCharacter.ResetRotationOrder();
            }

            if( targetCharacter != null )
            {
                CharacterFacing.FaceEachOther( context.Owner, targetCharacter, context.StageCtrl );

                targetCharacter.RefreshUseableSkillFlags( SituationType.OTHER_PHASE, UseableSkillScope.COMBAT_MODIFIER );
                targetCharacter.BattleLogic.SelectUseSkills( SituationType.OTHER_PHASE );

                context.BtlRtnCtrl.BtlCharaCdr.ApplyDamageExpect( context.Owner, targetCharacter );
            }

            context.Presenter.SetActiveActionResultExpect( targetCharacter != null, ParameterWindowType.Left );
        }

        static public bool TryAdjustRange( TargetingRangeContext context, int step, ref int currentRange, int maxRange, bool isMovingSkill, ref List<CharacterKey> attackTargets, ref Character targetCharacter )
        {
            return false;
        }

        static public int GetGhostTileIndex()
        {
            return -1;
        }
    }
}
