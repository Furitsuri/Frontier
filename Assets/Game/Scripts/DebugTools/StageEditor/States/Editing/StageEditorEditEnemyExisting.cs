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
    /// 配置済み敵キャラクターのパラメータを編集するクラス。
    /// Sub1/Sub2 で選択パラメータを前後に移動し、Sub3/Sub4 で値を増減します。
    /// Confirm で編集内容をコールバックに渡して反映し、カーソルモードへ戻ります。
    /// Cancel で編集前の状態に完全復元してカーソルモードへ戻ります。
    /// ExtraIntValues[0]=旧グリッドインデックス、[1]=新グリッドインデックス。
    /// </summary>
    public class StageEditorEditEnemyExisting : StageEditorEditBase
    {
        [Inject] private PrefabRegistry   _prefabReg        = null;
        [Inject] private CharacterFactory _characterFactory = null;

        private List<CharacterParamDescriptor> _params = new List<CharacterParamDescriptor>();
        private Character             _boundCharacter = null;
        private bool                  _confirmed      = false;

        // Cancel 時に復元するためのスナップショット
        private Vector3 _snapCharacterPosition;
        private int     _snapCursorTileIndex;
        private int     _snapLevel, _snapMaxHP, _snapAtk, _snapDef;
        private int     _snapMoveRange, _snapJumpForce, _snapMinAtkRange, _snapMaxAtkRange;
        private int     _snapSkillGaugeMax, _snapSkillGaugeRecovery, _snapPrefab;
        private int     _snapThinkType, _snapInitGridIndex, _snapInitDir;
        private int     _snapInterceptType, _snapInterceptGroupId;
        private int     _snapSkill1, _snapSkill2, _snapSkill3, _snapSkill4;
        private int     _snapPassive1, _snapPassive2;

        public override string GetSub12Label() => "PREV/NEXT\nPARAM";
        public override string GetSub34Label() => "DEC/INC\nVALUE";

        /// <summary>カーソルと連動させるキャラクターを設定します。Init() より前に呼んでください。</summary>
        public void SetBoundCharacter( Character character )
        {
            _boundCharacter = character;
        }

        public override void Init( Action<EditActionContext> callback )
        {
            base.Init( callback );
            BuildParamDescriptors();
            _refParams.SelectedCharacterParamIndex = 0;
            _confirmed = false;

            // 編集前の状態をスナップショット
            _snapLevel         = _refParams.CharacterLevel;
            _snapMaxHP         = _refParams.CharacterMaxHP;
            _snapAtk           = _refParams.CharacterAtk;
            _snapDef           = _refParams.CharacterDef;
            _snapMoveRange     = _refParams.CharacterMoveRange;
            _snapJumpForce     = _refParams.CharacterJumpForce;
            _snapMinAtkRange   = _refParams.CharacterMinAtkRange;
            _snapMaxAtkRange   = _refParams.CharacterMaxAtkRange;
            _snapSkillGaugeMax   = _refParams.CharacterSkillGaugeMax;
            _snapSkillGaugeRecovery   = _refParams.CharacterSkillGaugeRecovery;
            _snapPrefab        = _refParams.CharacterPrefab;
            _snapThinkType     = _refParams.CharacterThinkType;
            _snapInterceptType    = _refParams.CharacterInterceptType;
            _snapInterceptGroupId = _refParams.CharacterInterceptGroupId;
            _snapInitGridIndex = _refParams.CharacterInitGridIndex;
            _snapInitDir       = _refParams.CharacterInitDir;
            _snapSkill1            = _refParams.CharacterSkill1;
            _snapSkill2            = _refParams.CharacterSkill2;
            _snapSkill3            = _refParams.CharacterSkill3;
            _snapSkill4            = _refParams.CharacterSkill4;
            _snapPassive1          = _refParams.CharacterPassive1;
            _snapPassive2          = _refParams.CharacterPassive2;
            _snapCursorTileIndex   = _gridCursorCtrl != null ? _gridCursorCtrl.GetCurrentGridIndex() : 0;
            _snapCharacterPosition = _boundCharacter != null
                ? _boundCharacter.transform.position
                : Vector3.zero;
        }

        public override void Exit()
        {
            if ( !_confirmed )
            {
                bool prefabChanged = _refParams.CharacterPrefab != _snapPrefab;

                // Cancel による退出: パラメータとキャラクター位置を編集前に戻す
                _refParams.CharacterLevel        = _snapLevel;
                _refParams.CharacterMaxHP        = _snapMaxHP;
                _refParams.CharacterAtk          = _snapAtk;
                _refParams.CharacterDef          = _snapDef;
                _refParams.CharacterMoveRange    = _snapMoveRange;
                _refParams.CharacterJumpForce    = _snapJumpForce;
                _refParams.CharacterMinAtkRange  = _snapMinAtkRange;
                _refParams.CharacterMaxAtkRange  = _snapMaxAtkRange;
                _refParams.CharacterSkillGaugeMax  = _snapSkillGaugeMax;
                _refParams.CharacterSkillGaugeRecovery  = _snapSkillGaugeRecovery;
                _refParams.CharacterPrefab       = _snapPrefab;
                _refParams.CharacterThinkType    = _snapThinkType;
                _refParams.CharacterInterceptType    = _snapInterceptType;
                _refParams.CharacterInterceptGroupId = _snapInterceptGroupId;
                _refParams.CharacterInitGridIndex = _snapInitGridIndex;
                _refParams.CharacterInitDir       = _snapInitDir;
                _refParams.CharacterSkill1        = _snapSkill1;
                _refParams.CharacterSkill2        = _snapSkill2;
                _refParams.CharacterSkill3        = _snapSkill3;
                _refParams.CharacterSkill4        = _snapSkill4;
                _refParams.CharacterPassive1      = _snapPassive1;
                _refParams.CharacterPassive2      = _snapPassive2;

                if ( prefabChanged )
                {
                    // Prefabが変更されていた場合はモデル自体を元のPrefabで再生成する
                    RegenerateBoundCharacter( _snapPrefab, _snapCharacterPosition, ( Direction ) _snapInitDir );
                }
                else if ( _boundCharacter != null )
                {
                    _boundCharacter.SetPosition( _snapCharacterPosition );
                    _boundCharacter.SetRotation( ( Direction ) _snapInitDir );
                }

                if ( _gridCursorCtrl != null )
                {
                    _gridCursorCtrl.SetGridCursorTileIndex( _snapCursorTileIndex );
                    _gridCursorCtrl.SyncGridCursorPosition();
                }
            }
            _boundCharacter = null;
        }

        public override void Update()
        {
            base.Update();

            // カーソル位置から InitGridIndex をリアルタイム更新して表示に反映
            if ( _gridCursorCtrl != null && _refParams != null )
            {
                _refParams.CharacterInitGridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
            }

            if ( _boundCharacter == null || _gridCursorCtrl == null ) return;
            _boundCharacter.SetPosition( _gridCursorCtrl.GetGridCursorPosition() );
            _boundCharacter.SetRotation( ( Direction ) _refParams.CharacterInitDir );
        }

        private void BuildParamDescriptors()
        {
            // CharacterParamNames と同じ順・同じインデックスで項目を揃える
            // Prefab を変更した場合、AcceptSub3/4 側で _boundCharacter を新しいPrefabで再生成する
            _params = _refParams.CreateCharacterParamDescriptors( _prefabReg );
        }

        /// <summary>
        /// 移動先に他のキャラクター等が配置されている場合は確定を受け付けません(元の位置はそのまま確定できる)
        /// </summary>
        public override bool CanAcceptConfirm()
        {
            int newGridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
            return _refParams.CanPlaceCharacterAt( newGridIndex, _refParams.EditingCharacterGridIndex );
        }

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

        public override bool AcceptConfirm( InputContext context )
        {
            if ( !base.AcceptConfirm( context ) ) return false;

            _confirmed = true;
            int newGridIndex = _gridCursorCtrl.GetGridCursorX() + _gridCursorCtrl.GetGridCursorY() * _refParams.Col;
            _context.ExtraIntValues.Clear();
            _context.ExtraIntValues.Add( _refParams.EditingCharacterGridIndex );  // [0] 旧グリッドインデックス
            _context.ExtraIntValues.Add( newGridIndex );                       // [1] 新グリッドインデックス
            OwnCallback( _context );
            _boundCharacter = null;
            OnCompleted?.Invoke();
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

            if ( _refParams.SelectedCharacterParamIndex == ( int ) EditorCharacterParamTag.PREFAB ) RegenerateBoundCharacterAtCurrentPosition();
            return true;
        }

        public override bool AcceptSub4( InputContext context )
        {
            if ( !base.AcceptSub4( context ) ) return false;

            var p = _params[_refParams.SelectedCharacterParamIndex];
            p.Add( 1 );

            if ( _refParams.SelectedCharacterParamIndex == ( int ) EditorCharacterParamTag.PREFAB ) RegenerateBoundCharacterAtCurrentPosition();
            return true;
        }

        /// <summary>
        /// _boundCharacter の現在位置・向きを引き継いだ状態で、変更後のPrefabで再生成します。
        /// </summary>
        private void RegenerateBoundCharacterAtCurrentPosition()
        {
            Vector3 position = _boundCharacter != null ? _boundCharacter.transform.position : _snapCharacterPosition;
            Direction dir     = ( Direction ) _refParams.CharacterInitDir;

            RegenerateBoundCharacter( _refParams.CharacterPrefab, position, dir );
        }

        /// <summary>
        /// _boundCharacter を破棄し、指定Prefab・位置・向きで新しいCharacterを生成して差し替えます。
        /// GridIndexToCharacter の参照も新しいインスタンスへ更新します。
        /// (Prefabごとにモデルが異なるため、既存インスタンスの見た目を後から変更することは出来ません)
        /// </summary>
        private void RegenerateBoundCharacter( int prefabIdx, Vector3 position, Direction dir )
        {
            if ( _characterFactory == null )                                     return;
            var prefabs = _refParams.GetCharacterPrefabs( _prefabReg );
            if ( prefabs == null )                                              return;
            if ( prefabIdx < 0 || prefabs.Length <= prefabIdx )                 return;

            if ( _boundCharacter != null ) GameObject.Destroy( _boundCharacter.gameObject );

            _boundCharacter = _characterFactory.CreateCharacter( _refParams.EditingCharacterTag, prefabIdx );
            if ( _boundCharacter == null ) return;

            _boundCharacter.gameObject.name = $"[EnemyEditing_{_refParams.EditingCharacterGridIndex}]";
            _boundCharacter.SetPosition( position );
            _boundCharacter.SetRotation( dir );

            _refParams.GridIndexToCharacter[_refParams.EditingCharacterGridIndex] = _boundCharacter;
        }
    }
}

#endif // UNITY_EDITOR
