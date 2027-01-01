using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 落ちているアニマ(AnimaDropRegistry)をステージ上に表示するPresenterです。
    /// 内容が変化する度に、タイル毎の表示物(AnimaDropView)を過不足の無いよう揃えます。
    /// </summary>
    public class AnimaDropPresenter
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private AnimaDropRegistry _animaDropReg        = null;

        private readonly Dictionary<int, AnimaDropView> _views  = new Dictionary<int, AnimaDropView>();  // キー : タイルのインデックス

        public void Setup()
        {
            _animaDropReg.OnChanged += Refresh;
        }

        /// <summary>
        /// 指定のタイルに落ちているアニマを、キャラクターの頭上へ移動させます(獲得量の数字は非表示になります)。
        /// 移動の終了はIsMovingで確認してください
        /// </summary>
        public void LiftAbove( int tileIndex, Character character )
        {
            _views[tileIndex].LiftAbove( character.transform.position );
        }

        /// <summary>
        /// 頭上へ移動させたアニマを、キャラクターの体へ吸い込ませます。終了はIsMovingで確認してください
        /// </summary>
        public void AbsorbInto( int tileIndex, Character character )
        {
            _views[tileIndex].AbsorbInto( character.GetModelCenterPosition() );
        }

        /// <summary>
        /// 頭上へ移動させたアニマを、元のタイルへ戻します
        /// </summary>
        public void PutBack( int tileIndex )
        {
            ShowOnTile( tileIndex, _animaDropReg.Drops[tileIndex] );
        }

        /// <summary>
        /// 指定のタイルのアニマが移動(LiftAbove・AbsorbInto)している途中かを取得します
        /// </summary>
        public bool IsMoving( int tileIndex ) => _views[tileIndex].IsMoving;

        /// <summary>
        /// 指定のタイルのアニマの、光の球の現在位置を取得します
        /// </summary>
        public Vector3 GetBodyPosition( int tileIndex ) => _views[tileIndex].BodyPosition;

        /// <summary>
        /// 落ちているアニマの内容に合わせて、表示を更新します。
        /// 表示中のものは作り直さず数字のみを更新します(上下の動きが途中で最初に戻らないようにするため)
        /// </summary>
        private void Refresh()
        {
            foreach( int tileIndex in _views.Keys.Where( index => !_animaDropReg.Drops.ContainsKey( index ) ).ToList() )
            {
                if( _views[tileIndex] != null ) { Object.Destroy( _views[tileIndex].gameObject ); }
                _views.Remove( tileIndex );
            }

            foreach( var drop in _animaDropReg.Drops )
            {
                if( !_views.ContainsKey( drop.Key ) )
                {
                    var view = _hierarchyBld.CreateComponentAndOrganize<AnimaDropView>( _prefabReg.AnimaDropPrefab, false );
                    _views.Add( drop.Key, view );
                }

                ShowOnTile( drop.Key, drop.Value );
            }
        }

        private void ShowOnTile( int tileIndex, int amount )
        {
            _views[tileIndex].Show( _stageDataProvider.CurrentData.GetTileStaticData( tileIndex ).CharaStandPos, amount );
        }
    }
}
