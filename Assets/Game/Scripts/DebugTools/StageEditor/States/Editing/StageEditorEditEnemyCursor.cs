using System;
using UnityEngine;
using Zenject;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// 敵編集モードのデフォルトクラス。カーソル移動のみを行います。
    /// Sub1 で新規敵配置サブモードへ遷移します。陣営を選べる場合(StageEditRefParams.CanSelectCharacterTag)は、その前に陣営の選択を挟みます。
    /// カーソル下に配置済み敵がいる場合、Sub2 でその敵のパラメータ編集サブモードへ遷移します。
    /// Cancel で一つ前のサブモード、またはカーソルモードへ戻ります。
    /// </summary>
    public class StageEditorEditEnemyCursor : StageEditorEditBase
    {
        private enum SubMode { Cursor, SelectTag, NewPlacement, EditExisting }

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private SubMode                       _subMode          = SubMode.Cursor;
        private StageEditorEditEnemyNew      _newEdit           = null;
        private StageEditorEditEnemyExisting _existingEdit      = null;
        private int                          _prevCursorIndex   = -1;

        private Action<EditActionContext> _placeEnemyCallback  = null;
        private Action<EditActionContext> _editEnemyCallback   = null;
        private Action<EditActionContext> _deleteEnemyCallback = null;

        // ──── 初期化 ──────────────────────────────────────────────────────

        /// <summary>新規配置・既存編集・削除それぞれのコールバックを設定します。Init() より前に呼んでください。</summary>
        public void SetEnemyCallbacks( Action<EditActionContext> placeEnemyCb, Action<EditActionContext> editEnemyCb, Action<EditActionContext> deleteEnemyCb )
        {
            _placeEnemyCallback  = placeEnemyCb;
            _editEnemyCallback   = editEnemyCb;
            _deleteEnemyCallback = deleteEnemyCb;
        }

        public override void Init( Action<EditActionContext> callback )
        {
            // 基底の Setup のみ実行（callback は使わず独自コールバックを使用）
            _context = new EditActionContext();
            _context.Setup();

            _subMode         = SubMode.Cursor;
            _prevCursorIndex = -1;
            _newEdit         = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditEnemyNew>( false );
            _existingEdit    = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditEnemyExisting>( false );

            SyncRefParamsFlags();
        }

        public override void Exit()
        {
            if ( _subMode == SubMode.NewPlacement )      _newEdit?.Exit();
            else if ( _subMode == SubMode.EditExisting ) _existingEdit?.Exit();
            _subMode = SubMode.Cursor;
            SyncRefParamsFlags();
        }

        public override void Update()
        {
            base.Update();
            if ( _subMode == SubMode.NewPlacement )      _newEdit?.Update();
            else if ( _subMode == SubMode.EditExisting ) _existingEdit?.Update();

            // カーソル位置の敵有無をフレームごとに更新
            if ( _refParams != null ) _refParams.CharacterAtCursor = IsEnemyAtCursor();

            // カーソルモード中、カーソルが敵の上に移動したタイミングでパラメータ表示を更新
            if ( _subMode == SubMode.Cursor && _refParams != null && _gridCursorCtrl != null )
            {
                int gridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
                if ( gridIndex != _prevCursorIndex )
                {
                    _prevCursorIndex = gridIndex;
                    if ( _refParams.GridIndexToCharacterListIndex.ContainsKey( gridIndex ) )
                    {
                        _refParams.TryLoadCharacterAtGridIndex?.Invoke( gridIndex );
                    }
                }
            }
        }

        // ──── ラベル ──────────────────────────────────────────────────────

        public override string GetToolLabel()
        {
            return _subMode switch
            {
                SubMode.NewPlacement => _newEdit?.GetToolLabel(),
                SubMode.EditExisting => _existingEdit?.GetToolLabel(),
                _                    => null,
            };
        }

        public override string GetSub12Label()
        {
            return _subMode switch
            {
                SubMode.Cursor       => "NEW /\nDELETE",
                SubMode.NewPlacement => _newEdit?.GetSub12Label(),
                SubMode.EditExisting => _existingEdit?.GetSub12Label(),
                _                    => null,
            };
        }

        public override string GetSub34Label()
        {
            return _subMode switch
            {
                SubMode.Cursor       => null,
                SubMode.NewPlacement => _newEdit?.GetSub34Label(),
                SubMode.EditExisting => _existingEdit?.GetSub34Label(),
                _                    => null,
            };
        }

        public override GuideIcon DirectionGuideIcon => _subMode == SubMode.SelectTag ? GuideIcon.VERTICAL_CURSOR : base.DirectionGuideIcon;

        // ──── 入力受付判定 ────────────────────────────────────────────────

        public override bool CanAcceptConfirm()
        {
            if ( _subMode == SubMode.Cursor )            return IsEnemyAtCursor();
            if ( _subMode == SubMode.SelectTag )         return true;
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.CanAcceptConfirm() ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.CanAcceptConfirm() ?? false;
            return false;
        }

        public override bool CanAcceptCancel()
        {
            return _subMode != SubMode.Cursor;
        }

        public override bool CanAcceptTool()
        {
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.CanAcceptTool() ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.CanAcceptTool() ?? false;
            return false;
        }

        public override bool CanAcceptSub1()
        {
            if ( _subMode == SubMode.Cursor )            return true;
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.CanAcceptSub1() ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.CanAcceptSub1() ?? false;
            return false;
        }

        public override bool CanAcceptSub2()
        {
            if ( _subMode == SubMode.Cursor )            return IsEnemyAtCursor();  // カーソル下に敵がいれば削除可能
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.CanAcceptSub2() ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.CanAcceptSub2() ?? false;
            return false;
        }

        public override bool CanAcceptSub3()
        {
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.CanAcceptSub3() ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.CanAcceptSub3() ?? false;
            return false;
        }

        public override bool CanAcceptSub4()
        {
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.CanAcceptSub4() ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.CanAcceptSub4() ?? false;
            return false;
        }

        // ──── 入力処理 ────────────────────────────────────────────────────

        /// <summary>陣営の選択中: 選択肢を上下に移動。その他: グリッドカーソルを移動。</summary>
        public override bool AcceptDirection( InputContext context )
        {
            if ( _subMode != SubMode.SelectTag ) return base.AcceptDirection( context );

            int add = context.Cursor == Direction.FORWARD ? -1 : context.Cursor == Direction.BACK ? 1 : 0;
            if ( add == 0 ) return false;

            int count = _refParams.SelectableCharacterTags.Length;
            _refParams.SelectedCharacterTagIndex = ( _refParams.SelectedCharacterTagIndex + add + count ) % count;
            return true;
        }

        public override bool AcceptConfirm( InputContext context )
        {
            if ( _subMode == SubMode.Cursor )
            {
                if ( !context.GetButton( GameButton.Confirm ) ) return false;
                if ( !IsEnemyAtCursor() )                        return false;
                EnterEditExisting();
                return true;
            }
            if ( _subMode == SubMode.SelectTag )
            {
                if ( !context.GetButton( GameButton.Confirm ) ) return false;
                ApplySelectedTag();
                EnterNewPlacement();
                return true;
            }
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.AcceptConfirm( context ) ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.AcceptConfirm( context ) ?? false;
            return false;
        }

        public override bool AcceptCancel( InputContext context )
        {
            if ( !context.GetButton( GameButton.Cancel ) ) return false;

            // 新規配置からは、別の陣営を続けて配置できるよう陣営の選択へ戻る
            bool returnsToSelectTag = _subMode == SubMode.NewPlacement && _refParams.CanSelectCharacterTag;
            ReturnToCursor();
            if ( returnsToSelectTag ) EnterSelectTag();
            return true;
        }

        /// <summary>配置・編集中: 選択中の枠のスキルを外す。</summary>
        public override bool AcceptTool( InputContext context )
        {
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.AcceptTool( context ) ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.AcceptTool( context ) ?? false;
            return false;
        }

        /// <summary>カーソルモード: 新規配置サブモードへ遷移。その他: 前のパラメータへ。</summary>
        public override bool AcceptSub1( InputContext context )
        {
            if ( _subMode == SubMode.Cursor )
            {
                if ( !context.GetButton( GameButton.Sub1 ) ) return false;
                if ( _refParams.CanSelectCharacterTag ) EnterSelectTag();
                else                                    EnterNewPlacement();
                return true;
            }
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.AcceptSub1( context ) ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.AcceptSub1( context ) ?? false;
            return false;
        }

        /// <summary>カーソルモード: カーソル下の配置済み敵を削除。その他: 次のパラメータへ。</summary>
        public override bool AcceptSub2( InputContext context )
        {
            if ( _subMode == SubMode.Cursor )
            {
                if ( !context.GetButton( GameButton.Sub2 ) ) return false;
                if ( !IsEnemyAtCursor() )                    return false;
                DeleteEnemyAtCursor();
                return true;
            }
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.AcceptSub2( context ) ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.AcceptSub2( context ) ?? false;
            return false;
        }

        /// <summary>カーソル下に配置されている敵を削除コールバック経由で削除します。</summary>
        private void DeleteEnemyAtCursor()
        {
            int gridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;

            _context.ExtraIntValues.Clear();
            _context.ExtraIntValues.Add( gridIndex );   // [0] 削除対象のグリッドインデックス
            _deleteEnemyCallback?.Invoke( _context );

            // 削除によりカーソル下の敵有無・パラメータ表示・ボタン活性が変わるため更新
            _prevCursorIndex = -1;
            if ( _refParams != null ) _refParams.CharacterAtCursor = IsEnemyAtCursor();
            RefreshInputCodes?.Invoke();
        }

        public override bool AcceptSub3( InputContext context )
        {
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.AcceptSub3( context ) ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.AcceptSub3( context ) ?? false;
            return false;
        }

        public override bool AcceptSub4( InputContext context )
        {
            if ( _subMode == SubMode.NewPlacement )      return _newEdit?.AcceptSub4( context ) ?? false;
            if ( _subMode == SubMode.EditExisting )      return _existingEdit?.AcceptSub4( context ) ?? false;
            return false;
        }

        // ──── サブモード切り替え ──────────────────────────────────────────

        /// <summary>新規配置する陣営の選択に入ります。</summary>
        private void EnterSelectTag()
        {
            _subMode = SubMode.SelectTag;
            SyncRefParamsFlags();
            RefreshInputCodes?.Invoke();
        }

        /// <summary>選択した陣営を、新規配置する陣営に設定します。</summary>
        private void ApplySelectedTag()
        {
            var tag = _refParams.SelectableCharacterTags[_refParams.SelectedCharacterTagIndex];
            if ( tag == _refParams.EditingCharacterTag ) return;

            // プレハブの番号は陣営ごとに別の一覧を指すため、陣営が変わる場合は先頭から選び直す
            _refParams.EditingCharacterTag = tag;
            _refParams.CharacterPrefab         = 0;
            _refParams.ClearUnequipableSkills();
        }

        private void EnterNewPlacement()
        {
            _subMode = SubMode.NewPlacement;
            _newEdit.RefreshInputCodes = RefreshInputCodes;
            _newEdit.OnCompleted       = null;  // Confirm 後はモード維持。Cancel でカーソルモードへ戻る。
            _newEdit.Init( _placeEnemyCallback );
            SyncRefParamsFlags();
            RefreshInputCodes?.Invoke();
        }

        private void EnterEditExisting()
        {
            int gridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
            _refParams.TryLoadCharacterAtGridIndex?.Invoke( gridIndex );
            _refParams.EditingCharacterGridIndex = gridIndex;

            _subMode = SubMode.EditExisting;
            _existingEdit.RefreshInputCodes = RefreshInputCodes;
            _existingEdit.OnCompleted = () =>
            {
                // Confirm 後: 各マップのキーを新グリッドインデックスへ更新
                int newGridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
                if ( newGridIndex != gridIndex )
                {
                    // GridIndexToCharacter のキーを更新
                    if ( _refParams.GridIndexToCharacter.TryGetValue( gridIndex, out var movedChar ) )
                    {
                        _refParams.GridIndexToCharacter.Remove( gridIndex );
                        _refParams.GridIndexToCharacter[newGridIndex] = movedChar;
                    }
                    // GridIndexToCharacterListIndex のキーを更新
                    if ( _refParams.GridIndexToCharacterListIndex.TryGetValue( gridIndex, out int listIdx ) )
                    {
                        _refParams.GridIndexToCharacterListIndex.Remove( gridIndex );
                        _refParams.GridIndexToCharacterListIndex[newGridIndex] = listIdx;
                    }
                }
                ReturnToCursor();
            };

            // 配置済み・ロード済みキャラクターを共通マップから取得してカーソルにバインド
            _refParams.GridIndexToCharacter.TryGetValue( gridIndex, out var boundChar );
            _existingEdit.SetBoundCharacter( boundChar );
            _existingEdit.Init( _editEnemyCallback );
            SyncRefParamsFlags();
            RefreshInputCodes?.Invoke();
        }

        private void ReturnToCursor()
        {
            // NewPlacement から戻る場合は配置済みキャラクターを保持したまま遷移
            if ( _subMode == SubMode.NewPlacement )      _newEdit?.ExitKeepPlaced();
            else if ( _subMode == SubMode.EditExisting ) _existingEdit?.Exit();
            _subMode         = SubMode.Cursor;
            _prevCursorIndex = -1;
            SyncRefParamsFlags();
            RefreshInputCodes?.Invoke();
        }

        /// <summary>_refParams の UI 表示フラグを現在のサブモードに合わせて更新します。</summary>
        private void SyncRefParamsFlags()
        {
            if ( _refParams == null ) return;
            _refParams.CharacterSubModeActive      = _subMode == SubMode.NewPlacement || _subMode == SubMode.EditExisting;
            _refParams.IsSelectingCharacterTag = _subMode == SubMode.SelectTag;
        }

        // ──── ユーティリティ ──────────────────────────────────────────────

        private bool IsEnemyAtCursor()
        {
            if ( _refParams == null || _gridCursorCtrl == null ) return false;
            int gridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
            return _refParams.GridIndexToCharacterListIndex.ContainsKey( gridIndex );
        }
    }
}

#endif // UNITY_EDITOR
