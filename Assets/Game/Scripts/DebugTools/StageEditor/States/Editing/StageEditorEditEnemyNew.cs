#if UNITY_EDITOR

using Frontier.Combat;
using Frontier.Entities;
using Frontier.Registries;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// 新規敵キャラクターを配置するクラス。
    /// カーソル移動に合わせてプレビューを追従させ、InitGridIndex をリアルタイム更新します。
    /// Sub1/Sub2 で選択パラメータを前後に移動し、Sub3/Sub4 で値を増減します。Tool で選択中の枠のスキルを外します。
    /// Confirm で敵データを登録してプレビューをその場に固定し、新しいプレビューを生成します。
    /// Cancel (StageEditorEditEnemyCursor 経由) でカーソルモードに戻り、固定済みキャラクターをすべて破棄します。
    /// </summary>
    public class StageEditorEditEnemyNew : StageEditorEditBase
    {
        [Inject] private PrefabRegistry   _prefabReg        = null;
        [Inject] private CharacterFactory _characterFactory = null;

        private List<CharacterParamDescriptor> _params  = new List<CharacterParamDescriptor>();
        private Character             _previewCharacter  = null;
        private int                   _shownPrefabIndex  = -1;

        // Confirm で固定した配置済みキャラクター。Exit() で一括破棄。
        private List<Character>             _placedCharacters    = new List<Character>();
        // グリッドインデックス → キャラクター の逆引きマップ
        private Dictionary<int, Character>  _placedCharacterMap  = new Dictionary<int, Character>();

        public override string GetToolLabel()  => "REMOVE\nSKILL";
        public override string GetSub12Label() => "PREV/NEXT\nPARAM";
        public override string GetSub34Label() => "DEC/INC\nVALUE";

        // ──── 初期化 ──────────────────────────────────────────────────────

        public override void Init( Action<EditActionContext> callback )
        {
            base.Init( callback );
            BuildParamDescriptors();
            _refParams.SelectedCharacterParamIndex = 0;
            ShowPreview();
        }

        public override void Exit()
        {
            HidePreview();
            DestroyPlacedCharacters();
        }

        /// <summary>
        /// 敵エディット内の別サブモードへ遷移する際に呼びます。
        /// プレビューのみ非表示にし、配置済みキャラクターは保持します。
        /// </summary>
        public void ExitKeepPlaced()
        {
            HidePreview();
        }

        private void BuildParamDescriptors()
        {
            _params = _refParams.CreateCharacterParamDescriptors( _prefabReg );
        }

        // ──── 毎フレーム更新 ──────────────────────────────────────────────

        public override void Update()
        {
            base.Update();
            UpdatePreviewPosition();
        }

        private void UpdatePreviewPosition()
        {
            // カーソル位置から InitGridIndex をリアルタイム更新
            _refParams.CharacterInitGridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;

            if ( _previewCharacter == null ) return;
            _previewCharacter.SetPosition( _gridCursorCtrl.GetGridCursorPosition() );
            _previewCharacter.SetRotation( ( Direction ) _refParams.CharacterInitDir );
        }

        // ──── プレビュー管理 ──────────────────────────────────────────────

        private void ShowPreview()
        {
            RefreshPreview( force: true );
        }

        private void HidePreview()
        {
            if ( _previewCharacter != null )
            {
                GameObject.Destroy( _previewCharacter.gameObject );
                _previewCharacter = null;
                _shownPrefabIndex = -1;
            }
        }

        private void RefreshPreview( bool force = false )
        {
            int prefabIdx = _refParams.CharacterPrefab;

            if ( !force && prefabIdx == _shownPrefabIndex && _previewCharacter != null ) return;

            HidePreview();

            if ( _characterFactory == null ) return;
            var prefabs = _refParams.GetCharacterPrefabs( _prefabReg );
            if ( prefabs == null ) return;
            if ( prefabIdx < 0 || prefabs.Length <= prefabIdx ) return;

            _previewCharacter = _characterFactory.CreateCharacter( _refParams.EditingCharacterTag, prefabIdx );
            if ( _previewCharacter == null ) return;

            _previewCharacter.gameObject.name = "[EnemyPreview]";
            _shownPrefabIndex = prefabIdx;

            UpdatePreviewPosition();
        }

        /// <summary>
        /// 現在のプレビューキャラクターを配置位置で固定し、_placedCharacters に追加します。
        /// 新しいプレビューを生成して次の配置に備えます。
        /// </summary>
        private void FreezePreviewAndSpawnNext( int placedIndex )
        {
            if ( _previewCharacter != null )
            {
                _previewCharacter.gameObject.name = $"[EnemyPlaced_{placedIndex}]";
                _placedCharacters.Add( _previewCharacter );
                _placedCharacterMap[_refParams.CharacterInitGridIndex] = _previewCharacter;
                _refParams.GridIndexToCharacter[_refParams.CharacterInitGridIndex] = _previewCharacter;
                _previewCharacter = null;
                _shownPrefabIndex = -1;
            }

            ShowPreview();
        }

        private void DestroyPlacedCharacters()
        {
            foreach ( var c in _placedCharacters )
            {
                if ( c == null ) continue;

                // 共通マップからも除去
                foreach ( var kvp in new Dictionary<int, Character>( _refParams.GridIndexToCharacter ) )
                {
                    if ( kvp.Value == c )
                    {
                        _refParams.GridIndexToCharacter.Remove( kvp.Key );
                        break;
                    }
                }

                GameObject.Destroy( c.gameObject );
            }
            _placedCharacters.Clear();
            _placedCharacterMap.Clear();
        }

        // ──── 入力受付判定 ────────────────────────────────────────────────

        /// <summary>
        /// カーソル位置に既にキャラクター等が配置されている場合は確定を受け付けません。
        /// (同一タイルへの重複配置は、戦闘中にタイル位置からキャラクターを逆引きする処理を破綻させるため禁止する)
        /// </summary>
        public override bool CanAcceptConfirm()
        {
            return _refParams.CanPlaceCharacterAt( _refParams.CharacterInitGridIndex );
        }

        public override bool CanAcceptTool() => _refParams.CanRemoveSelectedSkill();

        public override bool CanAcceptSub1()
        {
            return _refParams.FindEnabledCharacterParamIndex( _refParams.SelectedCharacterParamIndex, -1 ) != _refParams.SelectedCharacterParamIndex;
        }

        public override bool CanAcceptSub2()
        {
            return _refParams.FindEnabledCharacterParamIndex( _refParams.SelectedCharacterParamIndex, 1 ) != _refParams.SelectedCharacterParamIndex;
        }

        public override bool CanAcceptSub3()
        {
            if ( _params.Count == 0 ) return false;
            return _params[_refParams.SelectedCharacterParamIndex].CanDecrease();
        }

        public override bool CanAcceptSub4()
        {
            if ( _params.Count == 0 ) return false;
            return _params[_refParams.SelectedCharacterParamIndex].CanIncrease();
        }

        // ──── 入力処理 ────────────────────────────────────────────────────

        /// <summary>
        /// 現在位置に敵データを登録し、プレビューをその場に固定して次の配置用プレビューを生成します。
        /// </summary>
        public override bool AcceptConfirm( InputContext context )
        {
            if ( !base.AcceptConfirm( context ) ) return false;

            _context.X = _gridCursorCtrl.GetGridCursorX();
            _context.Y = _gridCursorCtrl.GetGridCursorY();
            OwnCallback( _context );

            // 配置済みキャラクターとして現プレビューを固定し、次の配置用プレビューを生成
            FreezePreviewAndSpawnNext( _placedCharacters.Count );

            OnCompleted?.Invoke();
            return true;
        }

        public override bool AcceptTool( InputContext context )
        {
            if ( !base.AcceptTool( context ) ) return false;

            _refParams.RemoveSelectedSkill();
            return true;
        }

        public override bool AcceptSub1( InputContext context )
        {
            if ( !base.AcceptSub1( context ) ) return false;

            _refParams.SelectedCharacterParamIndex = _refParams.FindEnabledCharacterParamIndex( _refParams.SelectedCharacterParamIndex, -1 );
            return true;
        }

        public override bool AcceptSub2( InputContext context )
        {
            if ( !base.AcceptSub2( context ) ) return false;

            _refParams.SelectedCharacterParamIndex = _refParams.FindEnabledCharacterParamIndex( _refParams.SelectedCharacterParamIndex, 1 );
            return true;
        }

        public override bool AcceptSub3( InputContext context )
        {
            if ( !base.AcceptSub3( context ) ) return false;

            var p = _params[_refParams.SelectedCharacterParamIndex];
            p.Add( -1 );

            if ( _refParams.SelectedCharacterParamIndex == ( int ) EditorCharacterParamTag.PREFAB ) RefreshPreview();
            return true;
        }

        public override bool AcceptSub4( InputContext context )
        {
            if ( !base.AcceptSub4( context ) ) return false;

            var p = _params[_refParams.SelectedCharacterParamIndex];
            p.Add( 1 );

            if ( _refParams.SelectedCharacterParamIndex == ( int ) EditorCharacterParamTag.PREFAB ) RefreshPreview();
            return true;
        }
    }
}

#endif // UNITY_EDITOR
