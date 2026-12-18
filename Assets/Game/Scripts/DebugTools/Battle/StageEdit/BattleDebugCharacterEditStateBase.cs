using Frontier.Battle;
using Frontier.DebugTools.StageEditor;
using Frontier.Entities;
using System.Collections.Generic;
using System.Linq;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの味方編集・敵編集の基底クラスです。
    /// ステージエディタの敵配置と同じ編集処理で、キャラクターの配置・パラメータ・スキルを編集します(編集する陣営は派生クラスで決めます)
    /// </summary>
    public abstract class BattleDebugCharacterEditStateBase : BattleDebugEditStateBase
    {
        private static readonly StageEditMode[] CharacterEditModes = { StageEditMode.EDIT_ENEMY };

        [Inject] private BattleRoutineController _battle    = null;

        private StageEditCharacterOperations _charOps       = null;

        /// <summary>
        /// 編集する陣営
        /// </summary>
        protected abstract CHARACTER_TAG Tag { get; }

        protected override StageEditMode[] EditModes => CharacterEditModes;

        protected override StageEditCallbacks SetupEdit()
        {
            LazyInject.GetOrCreate( ref _charOps, () => _hierarchyBld.InstantiateWithDiContainer<StageEditCharacterOperations>( false ) );

            _refParams.EditingCharacterTag = Tag;
            _sizeAdjuster.SetGridCursorController( _gridCursorCtrl );

            // StageProp と、編集しない陣営のキャラクターの位置には置けないようにする(カーソルの大きさもそれらに合わせる)
            foreach( var prop in _setupSource.CloneStageProps() )
            {
                _sizeAdjuster.RegisterStagePropOccupied( prop.TileIndex, prop.Size );
            }
            var otherTag            = Tag == CHARACTER_TAG.PLAYER ? CHARACTER_TAG.ENEMY : CHARACTER_TAG.PLAYER;
            var otherGridIndices    = new HashSet<int>( _setupSource.GetCharacterGridIndices( otherTag ) );
            foreach( var gridIndex in otherGridIndices )
            {
                _sizeAdjuster.RegisterCharacterOccupied( gridIndex, Constants.GRID_SIZE_MIN );
            }
            _refParams.IsGridIndexBlocked = gridIndex => _sizeAdjuster.IsStagePropOccupied( gridIndex ) || otherGridIndices.Contains( gridIndex );

            // 戦闘の読込で生成した編集する陣営のキャラクターは隠し、編集側で管理するモデルへ置き換える
            // (編集を終えるとBattleSceneごと作り直すため、隠したままで構わない)
            foreach( var chara in _battle.BtlCharaCdr.GetCharacterEnumerable( Tag ).ToList() )
            {
                chara.gameObject.SetActive( false );
            }

            _charOps.Setup( _refParams, _sizeAdjuster );
            _charOps.SetCharacters( _setupSource.CloneCharacters( Tag ) );
            _charOps.ResetModified();

            var callbacks = new StageEditCallbacks();
            _charOps.FillCallbacks( callbacks );
            return callbacks;
        }

        protected override void ApplyEdit()
        {
            if( !_charOps.IsModified ) { return; }

            _setupSource.ApplyCharacterEdit( Tag, _charOps.Characters );
        }
    }

    /// <summary>
    /// 戦闘デバッグの味方編集です。敵の AI の項目(思考タイプ・迎撃)は扱わず、パッシブスキルを含めて編集します
    /// </summary>
    public class BattleDebugPlayerEditState : BattleDebugCharacterEditStateBase
    {
        protected override CHARACTER_TAG Tag => CHARACTER_TAG.PLAYER;
    }

    /// <summary>
    /// 戦闘デバッグの敵編集です
    /// </summary>
    public class BattleDebugEnemyEditState : BattleDebugCharacterEditStateBase
    {
        protected override CHARACTER_TAG Tag => CHARACTER_TAG.ENEMY;
    }
}

#endif // UNITY_EDITOR
