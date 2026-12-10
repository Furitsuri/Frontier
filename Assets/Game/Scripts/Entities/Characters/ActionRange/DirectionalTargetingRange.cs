using System;
using System.Collections.Generic;
using System.Linq;
using Frontier.Combat;
using Frontier.Stage;
using Frontier.UI;
using UnityEngine;

namespace Frontier.Entities
{
    public static class DirectionalTargetingRange
    {
        static public void AcceptDirection( TargetingRangeContext context, Direction dir, bool isMovingSkill, ref int currentRange, int maxRange )
        {
            var actionRangeCtrl = context.Owner.BattleLogic.ActionRangeCtrl;
            int tileIndex        = context.Owner.BattleParams.TmpParam.CurrentTileIndex;
            currentRange = maxRange;    // 方向指定を受け入れたタイミングでは最大レンジに設定しておき、以降の調整で有効なレンジを探す

            // 入力の方向を、カメラの角度に応じたステージ上の方向へ変換してから向かせる
            context.Owner.OrderRotate( context.StageCtrl.ConvertDirectionDependOnCameraAngle( dir ) );
            actionRangeCtrl.RefreshTargetableRange( TargetingMode.DIRECTIONAL, false, isMovingSkill, tileIndex, currentRange );

            // isMovingSkillの場合、壁やステージ端でゴーストがmaxRangeより手前に制限されることがある。
            // ここでcurrentRangeを実際のゴースト距離に同期しておかないと、次回のTryAdjustRangeが
            // 「名目上のレンジ」を基準に動いてしまい、1回目の縮小操作が見た目に反映されない不具合が起きる
            if( isMovingSkill )
            {
                SnapRangeToGhostDistance( context, tileIndex, ref currentRange );
            }
        }

		static public void RefreshTargetableRange( TargetingRangeContext context, bool isFirstRefresh, bool isMovingSkill, int tileIndex, int range, ActionableTileData actionableTileData )
		{
			int ghostTileIdx = ExtractTargetableTiles( tileIndex, context.Owner.GetOrderedForward(), range, isMovingSkill, context.Rules, context.StageCtrl, context.Owner.GetCharacterKey(), actionableTileData );

			// ゴーストのプレビューを更新
			if( isMovingSkill )
			{
				RefreshGhostPreview( context, ghostTileIdx );
				// 移動経路を示す(地上を移動するスキルは経路上のタイルの塗りの軌跡で、空中を移動するスキルは山なりの点の軌跡で示す。着地先が無い場合は消去される)
				context.Owner.BattleLogic.ActionRangeCtrl.ShowMovingSkillPath( tileIndex, ghostTileIdx, context.Rules.PathStyle );
			}
		}

        /// <summary>
        /// 出発タイルから指定の向きに沿った、射程内のターゲット可能タイル及び攻撃対象タイルを求めます。
        /// 移動を伴うスキルの場合は着地先も求め、着地先との位置関係から対象を絞り込みます。
        /// キャラクターの向きやゴーストの表示などには一切触れないため、AIの思考などで任意の位置・向きを試算する用途にも使用出来ます。
        /// </summary>
        /// <param name="dprtTileIdx">出発タイル</param>
        /// <param name="forward">向き</param>
        /// <param name="range">射程(移動を伴うスキルでは着地先として選べる距離)</param>
        /// <param name="isMovingSkill">移動を伴うスキルか</param>
        /// <param name="rules">スキル固有の範囲計算ルール</param>
        /// <param name="actionableTileData">攻撃可能範囲の計算済みデータ。ターゲット可能タイル及び攻撃対象タイルが追加されます</param>
        /// <returns>着地先のタイル。移動を伴わないスキルの場合、または着地先が存在しない場合は-1</returns>
        static public int ExtractTargetableTiles( int dprtTileIdx, Vector3 forward, int range, bool isMovingSkill, SkillRangeRules rules, StageController stageCtrl, CharacterKey selfKey, ActionableTileData actionableTileData )
        {
			Vector3 basePos = stageCtrl.GetTileStaticData( dprtTileIdx ).CharaStandPos;
			Vector3 baseForward = forward;
			baseForward.y = 0f;
			baseForward = baseForward.normalized;

            // 移動を伴うスキルでは、レンジは着地先として選べる距離を表す。
            // 着地タイルの更に先の相手を攻撃するスキルのため、その分だけ先のタイルまで含める
            int targetableRange = isMovingSkill ? range + rules.TargetableRangeMargin : range;

            foreach( var attackableMap in actionableTileData.AttackableTileMap )
            {
				// キャラクターの向きに沿ったタイル
				var targetTilePos = stageCtrl.GetTileStaticData( attackableMap.Key ).CharaStandPos;
				if(!Methods.IsMatchForward( baseForward, basePos, targetTilePos )) { continue; }

				// 指定範囲内のタイル
				var tileRange = stageCtrl.CalculateTotalRange( dprtTileIdx, attackableMap.Key );
				if( targetableRange < tileRange ) { continue; }

				// ターゲット可能タイルとして登録する
				actionableTileData.AddTargetableTile( attackableMap.Key, attackableMap.Value );
                // さらに、そのタイルが攻撃対象として有効な場合は攻撃対象タイルとして追加する
                // ATTACKABLE_TARGET_EXISTはRegisterAttackableTileで敵の存在時に立てられ、
                // DashSlash等の固有フィルタで着地不可な位置の敵については事前に降ろされている
                if( Methods.HasAnyFlag( attackableMap.Value.Flag, TileBitFlag.ATTACKABLE_TARGET_EXIST ) )
				{
					actionableTileData.AddAttackTargetTileIndex( attackableMap.Key );
				}
			}

			// 移動を伴う場合は、最も遠方の移動可能(キャラクターが存在しない)なタイルにターゲット可能レンジを合わせる
			// 攻撃対象が存在しなくても、移動可能なタイルがあれば実行可能とする(全てのタイルが移動不可の場合は着地先が存在せず実行不可)
			if( !isMovingSkill ) { return -1; }

			return AdjustRangeForMove( dprtTileIdx, range, rules, stageCtrl, selfKey, actionableTileData );
        }

		static public void RefreshFocusTarget( TargetingRangeContext context, bool isMovingSkill, ref List<CharacterKey> attackTargetCharaKeys, ref Character targetCharacter )
        {
            var actionRangeCtrl   = context.Owner.BattleLogic.ActionRangeCtrl;
            attackTargetCharaKeys = actionRangeCtrl.GetAttackTargetCharacterKeys();

            // 攻撃可能なグリッド内に敵がいた場合に標的グリッドを合わせる
            if( 0 < attackTargetCharaKeys.Count )
            {
                // 攻撃対象にしているキャラクターが更新された対象範囲に含まれている場合は何もしない
                if( null != targetCharacter && attackTargetCharaKeys.Contains( targetCharacter.GetCharacterKey() ) )
                {
                    return;
                }

                targetCharacter = context.BtlRtnCtrl.BtlCharaCdr.GetNearestCharacter( context.Owner, attackTargetCharaKeys );
                Debug.Assert( targetCharacter != null, "攻撃可能なグリッドが存在する場合、必ずターゲットキャラクターが存在するはずですが、nullが返されました。" );

                context.StageCtrl.ApplyTargetCursor2CharacterTile( true, targetCharacter );
                context.BtlRtnCtrl.BtlCharaCdr.ApplyDamageExpect( context.Owner, targetCharacter );
                context.Presenter.SetActiveActionResultExpect( true, ParameterWindowType.Left );
            }
            else
            {
                targetCharacter = null;

                // 攻撃可能なグリッドがない場合はカーソル位置(カメラ位置)をプレイヤーに合わせる
                context.StageCtrl.ApplyGridCursor2CharacterTileWithFocusCamera( context.Owner );
                // ターゲットキャラクターがいないため、ターゲットカーソル及び攻撃結果の表示はオフにする
                context.StageCtrl.SetActiveTargetCursor( false );
                context.Presenter.SetActiveActionResultExpect( false, ParameterWindowType.Left );
            }
        }

        /// <summary>
        /// step方向にcurrentRangeを調整します。有効なレンジが見つかれば更新します。
        /// 有効なレンジが存在しない場合は元の状態を復元してfalseを返します。
        /// isMovingSkillの場合、候補レンジをトリミングした後(AdjustRangeForMove適用後)に
        /// 着地先(ゴースト)が存在するかどうかを有効性の条件とします。
        /// 移動を伴うスキルは攻撃対象が存在しなくても実行可能とするため、攻撃対象の有無は問いません。
        /// </summary>
        static public bool TryAdjustRange( TargetingRangeContext context, int step, ref int currentRange, int maxRange, bool isMovingSkill, ref List<CharacterKey> attackTargets, ref Character targetCharacter )
        {
            var actionRangeCtrl = context.Owner.BattleLogic.ActionRangeCtrl;
            int tileIndex       = context.Owner.BattleParams.TmpParam.CurrentTileIndex;

            int limit           = ( step < 0 ) ? 1 : maxRange;
            int candidate       = currentRange + step;
            int prevGhostTileIdx = GetActiveGhostTileIndex( context );

            while( ( step < 0 ) ? ( candidate >= limit ) : ( candidate <= limit ) )
            {
                actionRangeCtrl.RefreshTargetableRange( TargetingMode.DIRECTIONAL, false, isMovingSkill, tileIndex, candidate );

                if( isMovingSkill )
                {
                    // 着地先(ゴースト)が存在し、かつ調整前から位置が変化した場合のみ有効とする
                    // (位置が変わらないレンジを有効とすると、操作しても見た目に変化しない調整となってしまうため)
                    int ghostTileIdx = GetActiveGhostTileIndex( context );
                    bool isValid     = 0 <= ghostTileIdx && ghostTileIdx != prevGhostTileIdx;

                    if( isValid )
                    {
                        currentRange = candidate;
                        RefreshAfterCurrentRangeChanged( context, currentRange, isMovingSkill, ref attackTargets, ref targetCharacter );
                        // isMovingSkillの場合、AdjustRangeForMoveによってゴーストが候補レンジより近い位置に
                        // 制限されることがある。currentRangeをゴーストの実効レンジに合わせて更新する。
                        SnapRangeToGhostDistance( context, tileIndex, ref currentRange );

                        return true;
                    }

                    candidate += step;
                }
                else
                {
                    currentRange = candidate;
                    RefreshAfterCurrentRangeChanged( context, currentRange, isMovingSkill, ref attackTargets, ref targetCharacter );
                    return true;
                }
            }

            // 有効なレンジが見つからなかった場合、元の状態を復元する
            RefreshAfterCurrentRangeChanged( context, currentRange, isMovingSkill, ref attackTargets, ref targetCharacter );
            return false;
        }

        /// <summary>
        /// 着地先(ゴースト)を決定し、着地先との位置関係からターゲット可能タイル及び攻撃対象を絞り込みます
        /// </summary>
        /// <returns>着地先のタイル。存在しない場合は-1</returns>
        static private int AdjustRangeForMove( int tileIndex, int range, SkillRangeRules rules, StageController stageCtrl, CharacterKey selfKey, ActionableTileData actionableTileData )
        {
            int ghostTileIdx = ResolveGhostTile( tileIndex, actionableTileData, stageCtrl, selfKey, range, rules.GhostResolver );

            // ゴースト位置より遠いタイルをターゲット可能マップおよび攻撃対象から除外する
            // スキル固有フィルタ (rules.RangeAdjustmentFilter) がある場合はそれに委譲し、
            // ない場合はデフォルト（ゴースト距離より遠いタイルをすべて除外）を適用する
            if( 0 <= ghostTileIdx )
            {
                int ghostRange = stageCtrl.CalculateTotalRange( tileIndex, ghostTileIdx );
                var rangeFilter = rules.RangeAdjustmentFilter;
                var toRemove = actionableTileData.TargetableTileMap.Keys
                    .Where( idx =>
                    {
                        int dist = stageCtrl.CalculateTotalRange( tileIndex, idx );
                        if( dist <= ghostRange ) { return false; }
                        // スキル固有フィルタがあれば委譲、なければデフォルト（全除外）
                        return rangeFilter == null || !rangeFilter( idx, ghostRange, dist, actionableTileData.TargetableTileMap[idx] );
                    } )
                    .ToList();
                foreach( int idx in toRemove )
                {
                    actionableTileData.DeleteAttackTargetTileIndex( idx );
                    actionableTileData.DeleteTileMap( TileMapType.TARGETABLE, idx );
                }

                // 残ったタイルのうち、着地先との位置関係から攻撃対象とならないもの(飛び越える相手など)を攻撃対象から外す
                var targetFilter = rules.AttackTargetFilter;
                if( targetFilter != null )
                {
                    var targetableMap      = actionableTileData.TargetableTileMap;
                    var toRemoveFromTarget = targetableMap.Keys
                        .Where( idx => !targetFilter( idx, ghostRange, stageCtrl.CalculateTotalRange( tileIndex, idx ), targetableMap[idx] ) )
                        .ToList();
                    foreach( int idx in toRemoveFromTarget )
                    {
                        actionableTileData.DeleteAttackTargetTileIndex( idx );
                    }
                }

                // 範囲の表示に用いるため、ターゲット可能タイルの内訳として、着地先と攻撃が及ぶタイルを記録する。
                // 攻撃が及ぶタイルは、相手の有無に依らず「そのタイルに相手がいれば攻撃対象となるタイル」とする
                var damageTileIndices = actionableTileData.TargetableTileMap
                    .Where( pair => pair.Key != ghostTileIdx && IsDamageTile( pair.Key, ghostRange, stageCtrl.CalculateTotalRange( tileIndex, pair.Key ), pair.Value, targetFilter ) )
                    .Select( pair => pair.Key )
                    .ToList();
                actionableTileData.SetMovingSkillTiles( ghostTileIdx, damageTileIndices );
            }
            else
            {
                actionableTileData.ClearTargetableTile();
                actionableTileData.ClearAttackTargetTileIndicies();
            }

            return ghostTileIdx;
        }

        /// <summary>
        /// 移動を伴うスキルについて、着地先以外のターゲット可能タイルが、攻撃が及ぶタイルかを判定します。
        /// スキル固有の判定(AttackTargetFilter)があればそれに従い、無ければ着地先より手前の、移動で通過するタイルを攻撃が及ぶタイルとします
        /// (AdjustRangeForMoveで、攻撃対象を着地先より手前に絞り込むデフォルトの処理と同じ条件)
        /// </summary>
        static private bool IsDamageTile( int tileIdx, int ghostRange, int tileDist, TileDynamicData tileData, TileDataHandler.AttackTargetFilter targetFilter )
        {
            return ( targetFilter != null ) ? targetFilter( tileIdx, ghostRange, tileDist, tileData ) : tileDist < ghostRange;
        }

        /// <summary>
        /// 移動を伴うスキルについて、出発タイルから前後左右いずれかの方向に着地先(ゴースト)が存在するかを判定します。
        /// 対象選択時と同じ着地先の決定処理を、方向ごとに適用して判定します。
        /// </summary>
        /// <param name="actionableTileData">攻撃可能範囲の計算済みデータ(AttackableTileMapのみ参照し、変更しません)</param>
        static public bool HasLandingTileInAnyDirection( int dprtTileIdx, ActionableTileData actionableTileData, StageController stageCtrl, CharacterKey selfKey, SkillRangeRules rules )
        {
            Vector3 basePos = stageCtrl.GetTileStaticData( dprtTileIdx ).CharaStandPos;
            Vector3[] directions = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

            foreach( var dir in directions )
            {
                // 対象選択時のRefreshTargetableRangeと同様に、向きに沿ったタイルをターゲット可能タイルとして抽出する
                var dirTileData = new ActionableTileData();
                foreach( var attackableMap in actionableTileData.AttackableTileMap )
                {
                    var targetTilePos = stageCtrl.GetTileStaticData( attackableMap.Key ).CharaStandPos;
                    if( !Methods.IsMatchForward( dir, basePos, targetTilePos ) ) { continue; }

                    dirTileData.AddTargetableTile( attackableMap.Key, attackableMap.Value );
                }

                // 実行可否の判定ではレンジによる制限を設けず、範囲内のいずれかに着地出来るかを調べる
                if( 0 <= ResolveGhostTile( dprtTileIdx, dirTileData, stageCtrl, selfKey, int.MaxValue, rules.GhostResolver ) ) { return true; }
            }

            return false;
        }

        /// <summary>
        /// ゴーストタイルを決定します。スキル固有リゾルバがあればそれを使い、なければデフォルト（最遠の空きタイル）を用います。
        /// </summary>
        static private int ResolveGhostTile( int tileIndex, ActionableTileData actionableTileData, StageController stageCtrl, CharacterKey selfKey, int landingRange, TileDataHandler.GhostTileResolver resolver )
        {
            return resolver != null
                ? resolver( tileIndex, actionableTileData, stageCtrl, selfKey, landingRange )
                : ResolveDefaultGhostTile( tileIndex, actionableTileData, stageCtrl, selfKey, landingRange );
        }

        /// <summary>
        /// デフォルトのゴーストタイル決定ロジック。着地先として選べる距離内のターゲット可能タイルのうち、最も遠い空きタイルを返します。
        /// </summary>
        static private int ResolveDefaultGhostTile( int tileIndex, ActionableTileData actionableTileData, StageController stageCtrl, CharacterKey selfKey, int landingRange )
        {
            int ghostTileIdx = -1;
            var sortedTargetableMap = actionableTileData.TargetableTileMap
                .Where( pair => stageCtrl.CalculateTotalRange( tileIndex, pair.Key ) <= landingRange )
                .OrderBy( pair => stageCtrl.CalculateTotalRange( tileIndex, pair.Key ) );

            foreach( var targetableMap in sortedTargetableMap )
            {
                // 立てないタイル(生存キャラクターが存在する、または他キャラクターが着地予約(RESERVED)している)は候補から除外する
                if( !targetableMap.Value.IsStandableBy( selfKey ) ) { continue; }
                ghostTileIdx = targetableMap.Key;
            }

            return ghostTileIdx;
        }

        static private void RefreshAfterCurrentRangeChanged( TargetingRangeContext context, int currentRange, bool isMovingSkill, ref List<CharacterKey> attackTargets, ref Character targetCharacter )
        {
            var actionRangeCtrl = context.Owner.BattleLogic.ActionRangeCtrl;
            int tileIndex       = context.Owner.BattleParams.TmpParam.CurrentTileIndex;

            actionRangeCtrl.RefreshTargetableRange( TargetingMode.DIRECTIONAL, false, isMovingSkill, tileIndex, currentRange );
            attackTargets = actionRangeCtrl.GetAttackTargetCharacterKeys();

            var prevTarget = targetCharacter;
            if( 0 < attackTargets.Count )
            {
                if( targetCharacter == null || !attackTargets.Contains( targetCharacter.GetCharacterKey() ) )
                {
                    targetCharacter = context.BtlRtnCtrl.BtlCharaCdr.GetNearestCharacter( context.Owner, attackTargets );
                }
            }
            else
            {
                targetCharacter = null;
            }

            if( prevTarget != targetCharacter )
            {
                if( targetCharacter != null )
                {
                    context.StageCtrl.ApplyTargetCursor2CharacterTile( true, targetCharacter );
                    context.BtlRtnCtrl.BtlCharaCdr.ApplyDamageExpect( context.Owner, targetCharacter );
                }
                else
                {
                    context.StageCtrl.ApplyGridCursor2CharacterTileWithFocusCamera( context.Owner );
                    context.StageCtrl.SetActiveTargetCursor( false );
                }
            }

            context.Presenter.SetActiveActionResultExpect( targetCharacter != null, ParameterWindowType.Left );
        }

        /// <summary>
        /// 指定のタイル位置にキャラクターのゴーストを配置します
        /// 指定のインデックスが無効な場合、ゴーストを表示しません
        /// </summary>
        static private void RefreshGhostPreview( TargetingRangeContext context, int tileIdx )
        {
            if( tileIdx < 0 )
            {
                context.Owner.SetGhostActive( false );
                return;
            }

            var targetTile  = context.StageCtrl.GetTileStaticData( tileIdx );
            var originalRot = Quaternion.LookRotation( Vector3.forward, Vector3.up );
            var rotatedRot  = Quaternion.LookRotation( context.Owner.GetOrderedForward(), Vector3.up );
            context.Owner.ShowGhostAt( tileIdx, targetTile.CharaStandPos, rotatedRot * Quaternion.Inverse( originalRot ) );
        }

        /// <summary>
        /// currentRangeを、実際に配置されているゴーストのタイルまでの距離に同期します。
        /// AdjustRangeForMoveは壁やステージ端でゴーストを候補レンジより手前に制限することがあるため、
        /// 名目上のレンジ値のまま次の調整を行うと「実際には変化のない縮小・拡大」が発生してしまいます。
        /// </summary>
        static private void SnapRangeToGhostDistance( TargetingRangeContext context, int tileIndex, ref int currentRange )
        {
            int ghostTileIdx = context.Owner.GetActiveGhostTileIndex();
            if( 0 <= ghostTileIdx )
            {
                currentRange = context.StageCtrl.CalculateTotalRange( tileIndex, ghostTileIdx );
            }
        }

        /// <summary>
        /// 表示中のゴーストのタイルインデックスを取得します。ゴーストが表示されていない場合は-1を返します。
        /// </summary>
        static private int GetActiveGhostTileIndex( TargetingRangeContext context )
        {
            return context.Owner.GetActiveGhostTileIndex();
        }

        static private bool IsExistOpponent( TileDynamicData tileDynamicData, CHARACTER_TAG ownerTag )
        {
            return tileDynamicData.CharaKey.IsValid() && BattleLogicBase.IsOpponentFaction[( int ) ownerTag]( tileDynamicData.CharaKey.CharacterTag );
        }
    }
}
