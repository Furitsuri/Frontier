using Frontier.Battle;
using Frontier.DebugTools.StageEditor;
using Frontier.Entities;
using System.Linq;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグのキャラクター編集です。
    /// ステージエディタの敵配置と同じ編集処理で、味方・敵の配置・パラメータ・スキルをまとめて編集します。
    /// 配置済みのキャラクターはカーソルで選んだキャラクターの陣営として、新規配置は先に一覧で選んだ陣営として編集します
    /// </summary>
    public class BattleDebugCharacterEditState : BattleDebugEditStateBase
    {
        private static readonly StageEditMode[] CharacterEditModes = { StageEditMode.EDIT_ENEMY };
        private static readonly CHARACTER_TAG[] EditTags            = { CHARACTER_TAG.PLAYER, CHARACTER_TAG.ENEMY };
        private static readonly string[] EditTagNames               = EditTags.Select( tag => tag.ToString() ).ToArray();

        private const string SelectTagTitle                         = "NEW CHARACTER";

        [Inject] private BattleRoutineController _battle    = null;

        private StageEditCharacterOperations _charOps       = null;

        protected override StageEditMode[] EditModes => CharacterEditModes;

        public override bool Update()
        {
            bool isEnd = base.Update();

            // 新規配置する陣営を選んでいる間だけ、その一覧を表示する
            if( _refParams.IsSelectingCharacterTag )
            {
                _presenter.ShowList( SelectTagTitle, EditTagNames, _refParams.SelectedCharacterTagIndex );
            }
            else
            {
                _presenter.HideMenu();
            }

            return isEnd;
        }

        /// <summary>
        /// 最も番号の若いキャラクターの位置からカーソルを始めます(同じ番号なら味方を優先し、誰もいなければ原点にする)
        /// </summary>
        protected override int GetInitialCursorIndex()
        {
            return _setupSource.CloneCharacters()
                .OrderBy( data => data.status.characterIndex )
                .Select( data => data.InitGridIndex )
                .FirstOrDefault();
        }

        protected override StageEditCallbacks SetupEdit()
        {
            LazyInject.GetOrCreate( ref _charOps, () => _hierarchyBld.InstantiateWithDiContainer<StageEditCharacterOperations>( false ) );

            _refParams.SelectableCharacterTags  = EditTags;
            _refParams.EditingCharacterTag      = CHARACTER_TAG.PLAYER;
            _sizeAdjuster.SetGridCursorController( _gridCursorCtrl );

            // StageProp の位置には置けないようにする(カーソルの大きさもそれらに合わせる)
            foreach( var prop in _setupSource.CloneStageProps() )
            {
                _sizeAdjuster.RegisterStagePropOccupied( prop.TileIndex, prop.Size );
            }
            _refParams.IsGridIndexBlocked = _sizeAdjuster.IsStagePropOccupied;

            // 戦闘の読込で生成したキャラクターは隠し、編集側で管理するモデルへ置き換える
            // (編集を終えるとBattleSceneごと作り直すため、隠したままで構わない)
            foreach( var chara in EditTags.SelectMany( tag => _battle.BtlCharaCdr.GetCharacterEnumerable( tag ) ).ToList() )
            {
                chara.gameObject.SetActive( false );
            }

            _charOps.Setup( _refParams, _sizeAdjuster );
            _charOps.SetCharacters( _setupSource.CloneCharacters() );
            _charOps.ResetModified();

            var callbacks = new StageEditCallbacks();
            _charOps.FillCallbacks( callbacks );
            return callbacks;
        }

        protected override void ApplyEdit()
        {
            if( !_charOps.IsModified ) { return; }

            _setupSource.ApplyCharacterEdit( _charOps.Characters );
        }
    }
}

#endif // UNITY_EDITOR
