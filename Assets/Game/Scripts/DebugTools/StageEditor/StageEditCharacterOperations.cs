using Frontier.Combat;
using Frontier.Entities;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;
using static Frontier.Loaders.BattleFileLoader;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// キャラクターの配置・編集・削除と、配置したキャラクターのモデルの管理を行います。
    /// 配置済みのキャラクターの陣営は各データの characterTag で、新規配置する陣営は StageEditRefParams.EditingCharacterTag で決まります
    /// (ステージエディタの敵配置と、戦闘デバッグのキャラクター編集で共有します)
    /// </summary>
    public class StageEditCharacterOperations
    {
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private CharacterFactory _characterFactory     = null;

        private StageEditRefParams _refParams                   = null;
        private GridCursorSizeAdjuster _sizeAdjuster            = null;
        private List<CharacterDeployData> _characters           = new List<CharacterDeployData>();

        /// <summary>
        /// 配置しているキャラクターのデータ
        /// </summary>
        public IReadOnlyList<CharacterDeployData> Characters => _characters;

        /// <summary>
        /// 最後に ResetModified を呼んでから、キャラクターを変更したか
        /// </summary>
        public bool IsModified { get; private set; } = false;

        public void ResetModified() { IsModified = false; }

        /// <summary>
        /// 編集に使うパラメータ等を設定します
        /// </summary>
        public void Setup( StageEditRefParams refParams, GridCursorSizeAdjuster sizeAdjuster )
        {
            _refParams      = refParams;
            _sizeAdjuster   = sizeAdjuster;

            _refParams.TryLoadEnemyAtGridIndex = TryLoadAtGridIndex;
        }

        /// <summary>
        /// キャラクターの配置・編集・削除の処理を、編集クラスへ渡す処理の束に設定します
        /// </summary>
        public void FillCallbacks( StageEditCallbacks callbacks )
        {
            callbacks.PlaceEnemy    = Place;
            callbacks.EditEnemy     = Edit;
            callbacks.DeleteEnemy   = Delete;
        }

        /// <summary>
        /// 列数・行数の変更後に、キャラクターも同じ位置へ置き直すよう、変更の処理に続けて行う処理を追加します
        /// </summary>
        public void FollowTileGridResize( StageEditCallbacks callbacks )
        {
            var resizeTileGrid          = callbacks.ResizeTileGrid;
            callbacks.ResizeTileGrid    = context =>
            {
                int oldCol = _stageDataProvider.CurrentData.TileColNum;
                resizeTileGrid( context );
                RemapToResizedGrid( oldCol, _stageDataProvider.CurrentData.TileColNum, _stageDataProvider.CurrentData.TileRowNum );
            };
        }

        /// <summary>
        /// 配置するキャラクターを置き換え、そのモデルを生成します(配置済みのモデルは破棄します)
        /// </summary>
        public void SetCharacters( IEnumerable<CharacterDeployData> deployDatas )
        {
            DestroyVisuals();
            foreach( var data in _characters )
            {
                _sizeAdjuster.UnregisterCharacterOccupied( data.InitGridIndex, Constants.GRID_SIZE_MIN );
            }
            _characters.Clear();
            _refParams.GridIndexToEnemyListIndex.Clear();

            foreach( var data in deployDatas )
            {
                _refParams.GridIndexToEnemyListIndex[data.InitGridIndex] = _characters.Count;
                _characters.Add( data );
                _sizeAdjuster.RegisterCharacterOccupied( data.InitGridIndex, Constants.GRID_SIZE_MIN );
            }

            SpawnVisuals();
        }

        /// <summary>
        /// 列数・行数の変更に合わせて、キャラクターを同じ位置へ置き直します。ステージに収まらなくなったキャラクターは取り除きます
        /// </summary>
        private void RemapToResizedGrid( int oldCol, int newCol, int newRow )
        {
            if( oldCol == newCol && _characters.TrueForAll( data => data.InitGridIndex < newCol * newRow ) ) { return; }

            var remapped = new List<CharacterDeployData>();
            foreach( var data in _characters )
            {
                if( !StageEditOperations.TryRemapGridIndex( data.InitGridIndex, oldCol, newCol, newRow, Constants.GRID_SIZE_MIN, out int newIndex ) )
                {
                    Debug.Log( $"[StageEditor] ステージに収まらなくなったため、キャラクターを取り除きました (GridIndex={data.InitGridIndex})" );
                    continue;
                }

                var moved = data;
                moved.InitGridIndex = newIndex;
                remapped.Add( moved );
            }

            SetCharacters( remapped );
            IsModified = true;
        }

        /// <summary>
        /// 配置しているキャラクターのモデルをすべて破棄します
        /// </summary>
        public void DestroyVisuals()
        {
            // 新規配置で固定したモデルも含め、マップに登録された全てのモデルを破棄する
            foreach( var chara in _refParams.GridIndexToCharacter.Values )
            {
                if( chara != null ) { GameObject.Destroy( chara.gameObject ); }
            }
            _refParams.GridIndexToCharacter.Clear();
        }

        /// <summary>
        /// キャラクターのデータをテンプレート(_refParams)から作成して登録します
        /// </summary>
        private void Place( EditActionContext context )
        {
            // 味方は名前等の表示用の項目も要るため、既定の味方のステータスを元にする
            var status = _refParams.EditingCharacterTag == CHARACTER_TAG.PLAYER ? DefaultCharacterStatus.CreatePlayerStatus() : new Status();
            if( _refParams.EditingCharacterTag != CHARACTER_TAG.PLAYER ) { status.Setup(); }
            status.characterTag     = _refParams.EditingCharacterTag;
            status.characterIndex   = _characters.Count( d => d.status.characterTag == status.characterTag );   // 番号は陣営ごとに振る

            var data = new CharacterDeployData { status = status };
            ApplyTemplate( ref data, _refParams.EnemyInitGridIndex );

            _refParams.GridIndexToEnemyListIndex[data.InitGridIndex] = _characters.Count;
            _characters.Add( data );
            _sizeAdjuster.RegisterCharacterOccupied( data.InitGridIndex, Constants.GRID_SIZE_MIN );
            IsModified = true;
            Debug.Log( $"[StageEditor] キャラクターを登録しました (Tag={status.characterTag} Index={data.status.characterIndex} Prefab={data.status.PrefabIndex} Level={data.status.Level})" );
        }

        /// <summary>
        /// 配置済みキャラクターのデータを現在の _refParams 値で更新します。
        /// context.ExtraIntValues[0] に元のグリッドインデックス、[1] に移動先のグリッドインデックスが格納されていることを前提とします。
        /// </summary>
        private void Edit( EditActionContext context )
        {
            if ( context.ExtraIntValues.Count == 0 ) return;

            int oldGridIndex = context.ExtraIntValues[0];
            int newGridIndex = context.ExtraIntValues.Count >= 2 ? context.ExtraIntValues[1] : oldGridIndex;

            if ( !_refParams.GridIndexToEnemyListIndex.TryGetValue( oldGridIndex, out int listIndex ) ) return;

            _sizeAdjuster.UnregisterCharacterOccupied( oldGridIndex, Constants.GRID_SIZE_MIN );

            // グリッドインデックスが変わった場合は辞書キーを更新
            if ( newGridIndex != oldGridIndex )
            {
                _refParams.GridIndexToEnemyListIndex.Remove( oldGridIndex );
                _refParams.GridIndexToEnemyListIndex[newGridIndex] = listIndex;
            }

            _sizeAdjuster.RegisterCharacterOccupied( newGridIndex, Constants.GRID_SIZE_MIN );

            var data = _characters[listIndex];
            ApplyTemplate( ref data, newGridIndex );
            _characters[listIndex] = data;
            IsModified = true;

            Debug.Log( $"[StageEditor] キャラクターを更新しました (ListIndex={listIndex} GridIndex={oldGridIndex}→{newGridIndex})" );
        }

        /// <summary>
        /// 配置済みのキャラクターを削除します。
        /// context.ExtraIntValues[0] に対象のグリッドインデックスが格納されていることを前提とします。
        /// リストを詰めたうえで、各マップと CharacterIndex を再構築します。
        /// </summary>
        private void Delete( EditActionContext context )
        {
            if ( context.ExtraIntValues.Count == 0 ) return;

            int gridIndex = context.ExtraIntValues[0];
            if ( !_refParams.GridIndexToEnemyListIndex.TryGetValue( gridIndex, out int listIndex ) ) return;

            // モデルを破棄
            if ( _refParams.GridIndexToCharacter.TryGetValue( gridIndex, out var chara ) )
            {
                if ( chara != null ) GameObject.Destroy( chara.gameObject );
                _refParams.GridIndexToCharacter.Remove( gridIndex );
            }

            // 占有タイル登録を解除
            _sizeAdjuster.UnregisterCharacterOccupied( gridIndex, Constants.GRID_SIZE_MIN );

            // データ本体をリストから削除（以降の要素が前へ詰まる）
            _characters.RemoveAt( listIndex );

            // リストを詰めたことでインデックスがずれるため、マップと CharacterIndex を再構築する
            // (CharacterIndex は陣営ごとの番号のため、陣営ごとに数えて振り直す)
            var tagCounts = new Dictionary<CHARACTER_TAG, int>();
            _refParams.GridIndexToEnemyListIndex.Clear();
            for ( int i = 0; i < _characters.Count; ++i )
            {
                var d = _characters[i];
                tagCounts.TryGetValue( d.status.characterTag, out int tagCount );
                tagCounts[d.status.characterTag] = tagCount + 1;
                d.status.characterIndex = tagCount; // CharacterDeployData は構造体のため書き戻す
                _characters[i] = d;
                _refParams.GridIndexToEnemyListIndex[d.InitGridIndex] = i;
            }
            IsModified = true;

            Debug.Log( $"[StageEditor] キャラクターを削除しました (GridIndex={gridIndex})" );
        }

        /// <summary>
        /// 指定グリッドインデックスに配置されているキャラクターのデータを _refParams に読み込みます(編集中の陣営も、そのキャラクターに合わせます)。
        /// </summary>
        private bool TryLoadAtGridIndex( int gridIndex )
        {
            if ( !_refParams.GridIndexToEnemyListIndex.TryGetValue( gridIndex, out int listIndex ) ) return false;

            var data = _characters[listIndex];
            _refParams.EditingCharacterTag      = data.status.characterTag;
            _refParams.EnemyLevel               = data.status.Level;
            _refParams.EnemyMaxHP               = data.status.MaxHP;
            _refParams.EnemyAtk                 = data.status.Atk;
            _refParams.EnemyDef                 = data.status.Def;
            _refParams.EnemyMoveRange           = data.status.moveRange;
            _refParams.EnemyJumpForce           = data.status.jumpForce;
            _refParams.EnemyAtkRange            = data.status.attackRange;
            _refParams.EnemySkillGaugeMax       = data.status.maxSkillGauge;
            _refParams.EnemySkillGaugeRecovery  = data.status.recoverySkillGauge;
            _refParams.EnemyPrefab              = data.status.PrefabIndex;
            _refParams.EnemyThinkType           = data.ThinkType;
            _refParams.EnemyInterceptType       = data.InterceptType;
            _refParams.EnemyInterceptGroupId    = data.InterceptGroupId;
            _refParams.EnemyInitGridIndex       = data.InitGridIndex;
            _refParams.EnemyInitDir             = data.InitDir;
            _refParams.EnemySkill1              = GetSlot( data.status.EquipSkills, 0, ActiveSkillID.NONE );
            _refParams.EnemySkill2              = GetSlot( data.status.EquipSkills, 1, ActiveSkillID.NONE );
            _refParams.EnemySkill3              = GetSlot( data.status.EquipSkills, 2, ActiveSkillID.NONE );
            _refParams.EnemySkill4              = GetSlot( data.status.EquipSkills, 3, ActiveSkillID.NONE );
            _refParams.EnemyPassive1            = GetSlot( data.status.PassiveSkills, 0, PassiveSkillID.NONE );
            _refParams.EnemyPassive2            = GetSlot( data.status.PassiveSkills, 1, PassiveSkillID.NONE );
            return true;
        }

        /// <summary>
        /// テンプレート(_refParams)の値をキャラクターのデータへ書き込みます(新規配置・編集で共有)
        /// </summary>
        private void ApplyTemplate( ref CharacterDeployData data, int gridIndex )
        {
            data.status.Level               = _refParams.EnemyLevel;
            data.status.CurHP               = data.status.MaxHP = _refParams.EnemyMaxHP;
            data.status.Atk                 = _refParams.EnemyAtk;
            data.status.Def                 = _refParams.EnemyDef;
            data.status.moveRange           = _refParams.EnemyMoveRange;
            data.status.jumpForce           = _refParams.EnemyJumpForce;
            data.status.attackRange         = _refParams.EnemyAtkRange;
            data.status.CurSkillGauge       = data.status.maxSkillGauge = Math.Min( _refParams.EnemySkillGaugeMax, Constants.SKILL_GAUGE_MAX );
            data.status.recoverySkillGauge  = _refParams.EnemySkillGaugeRecovery;
            data.status.PrefabIndex         = _refParams.EnemyPrefab;
            data.status.EquipSkills         = new ActiveSkillID[] { ( ActiveSkillID ) _refParams.EnemySkill1, ( ActiveSkillID ) _refParams.EnemySkill2, ( ActiveSkillID ) _refParams.EnemySkill3, ( ActiveSkillID ) _refParams.EnemySkill4 };
            data.status.PassiveSkills       = new PassiveSkillID[] { ( PassiveSkillID ) _refParams.EnemyPassive1, ( PassiveSkillID ) _refParams.EnemyPassive2 };
            data.status.EnsureSkillSlots();     // 枠数を定数に揃える

            // 思考タイプ・迎撃の設定は敵の AI のための項目のため、味方では使わない
            bool isEnemy                    = data.status.characterTag == CHARACTER_TAG.ENEMY;
            data.ThinkType                  = isEnemy ? _refParams.EnemyThinkType : 0;
            data.InterceptType              = isEnemy ? _refParams.EnemyInterceptType : 0;
            data.InterceptGroupId           = isEnemy ? _refParams.EnemyInterceptGroupId : 0;
            data.InitGridIndex              = gridIndex;
            data.InitDir                    = _refParams.EnemyInitDir;
        }

        /// <summary>
        /// 配置しているキャラクターのモデルを生成します
        /// </summary>
        private void SpawnVisuals()
        {
            foreach ( var data in _characters )
            {
                var chara = _characterFactory.CreateCharacter( data.status.characterTag, data.status.PrefabIndex );
                if ( chara == null ) continue;

                chara.gameObject.name = $"[{data.status.characterTag}Loaded_{data.status.characterIndex}]";

                var pos = _stageDataProvider.CurrentData.GetTileStaticData( data.InitGridIndex ).CharaStandPos;

                chara.SetPosition( pos );
                chara.SetRotation( ( Direction ) data.InitDir );

                chara.RefreshOccupiedTileIndices( data.InitGridIndex, _stageDataProvider.CurrentData.TileColNum );

                _refParams.GridIndexToCharacter[data.InitGridIndex] = chara;
            }
        }

        private static int GetSlot<T>( T[] slots, int index, T none ) where T : Enum
        {
            return Convert.ToInt32( slots != null && index < slots.Length ? slots[index] : none );
        }
    }
}

#endif // UNITY_EDITOR
