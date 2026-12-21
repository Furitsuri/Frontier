#if UNITY_EDITOR

using Frontier.DebugTools.StageEditor;
using Frontier.Entities;
using System.Linq;
using static Frontier.DebugTools.StageEditor.StageEditorController;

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

        protected override StageEditMode[] EditModes => CharacterEditModes;
        protected override bool AdjustsCursorSize => false;

        public override void Init( object context )
        {
            base.Init( context );

            _session.RefParams.SelectableCharacterTags  = EditTags;
            _session.RefParams.EditingCharacterTag      = CHARACTER_TAG.PLAYER;
        }

        public override bool Update()
        {
            bool isEnd = base.Update();

            // 新規配置する陣営を選んでいる間だけ、その一覧を表示する
            if( _session.RefParams.IsSelectingCharacterTag )
            {
                _presenter.ShowList( SelectTagTitle, EditTagNames, _session.RefParams.SelectedCharacterTagIndex );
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
    }
}

#endif // UNITY_EDITOR
