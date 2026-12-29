using Frontier.Combat;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Constants;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// ステージエディターのコントローラー
    /// </summary>
    public class StageEditorController : FocusRoutineBase
    {
        public class StageEditRefParams
        {
            public StageEditMode EditMode   = StageEditMode.EDIT_TILE;      // 編集モード
            public int MaxDeployableUnits   = DEPLOYABLE_UNIT_DEFAULT_NUM;  // 配置可能ユニット数
            public int Row                  = 10;                           // タイルの行数
            public int Col                  = 10;                           // タイルの列数
            public int SelectedType         = 0;                            // 選択中のタイルタイプ
            public float SelectedHeight     = 0;                            // 選択中のタイル高さ

            /// <summary>
            /// 前/次モードへの切替コールバック。StageEditorEditingState が Init 時に設定します。
            /// ColorPickerWindow のような、Game View から OS キーボードフォーカスを奪う EditorWindow から、
            /// 通常の Tool/Info 入力(Game Viewフォーカス依存の旧Input Manager経由)を介さずに
            /// 直接モード切替を呼び出すための経路です。
            /// </summary>
            public Action GoToPreviousMode = null;
            public Action GoToNextMode     = null;

            // --- 敵配置テンプレート ---
            // 戦闘デバッグのキャラクター編集でも同じ項目・編集クラスを使う(EditingCharacterTag で陣営を切り替える)。
            // 名前の Enemy は「EDIT_ENEMY モードで編集するキャラクター」の意味で、味方の編集中は味方の値を表す

            /// <summary>EDIT_ENEMY モードで編集する陣営(ステージエディタでは常に ENEMY)</summary>
            public CHARACTER_TAG EditingCharacterTag = CHARACTER_TAG.ENEMY;

            /// <summary>新規配置の前に選ぶ陣営の選択肢(ステージエディタは敵のみを配置するため空のままとし、選択を挟まない)</summary>
            public CHARACTER_TAG[] SelectableCharacterTags = Array.Empty<CHARACTER_TAG>();

            /// <summary>SelectableCharacterTags のうち、選択中(前回選んだ)の陣営の番号</summary>
            public int SelectedCharacterTagIndex = 0;

            /// <summary>新規配置する陣営を選択中か</summary>
            public bool IsSelectingCharacterTag = false;

            /// <summary>新規配置で陣営を選べるか</summary>
            public bool CanSelectCharacterTag => 0 < SelectableCharacterTags.Length;

            public int CharacterLevel         = 1;
            public int CharacterMaxHP         = 100;
            public int CharacterAtk           = 10;
            public int CharacterDef           = 5;
            public int CharacterMoveRange     = 4;
            public int CharacterJumpForce     = 2;
            public int CharacterSkillGaugeMax   = 100;
            public int CharacterSkillGaugeRecovery   = 10;
            public int CharacterPrefab        = 0;
            public int CharacterThinkType     = 0;
            public int CharacterInterceptType    = ( int ) InterceptType.SOLO;  // ThinkType が INTERCEPT の場合のみ有効
            public int CharacterInterceptGroupId = 0;                           // InterceptType が GROUP の場合のみ有効
            public int CharacterInitGridIndex = 0;
            public int CharacterInitDir       = ( int ) Direction.BACK;
            /// <summary>装備スキル(先頭の枠から詰めて並べ、途中に空き枠を持たない。Status.PackSkillSlots参照)</summary>
            public ActiveSkillID[] CharacterSkills      = null;
            /// <summary>パッシブスキル(並べ方は CharacterSkills と同じ)</summary>
            public PassiveSkillID[] CharacterPassives   = null;
            public int SelectedCharacterParamIndex = 0;

            /// <summary>
            /// キャラクターを置けないグリッドインデックスかを返します(他の陣営のキャラクター・StageProp の位置等)。
            /// null の場合は同じ陣営のキャラクターとの重なりのみ判定します
            /// </summary>
            public Func<int, bool> IsGridIndexBlocked = null;

            /// <summary>配置済み敵の (グリッドインデックス → _enemyStatusList インデックス) マップ</summary>
            public Dictionary<int, int> GridIndexToCharacterListIndex = new Dictionary<int, int>();

            /// <summary>配置済み・ロード済み敵の (グリッドインデックス → Character) マップ。ビジュアル管理に使用。</summary>
            public Dictionary<int, Character> GridIndexToCharacter = new Dictionary<int, Character>();

            /// <summary>現在編集中の既存敵のグリッドインデックス。EditExisting サブモードでのみ有効。</summary>
            public int EditingCharacterGridIndex = -1;

            /// <summary>グリッドインデックスから敵データを _refParams に読み込むコールバック。Controller が設定します。</summary>
            public Func<int, bool> TryLoadCharacterAtGridIndex = null;

            /// <summary>NewPlacement / EditExisting サブモード中は true。EditParam パネルの表示制御に使用。</summary>
            public bool CharacterSubModeActive = false;

            /// <summary>カーソル下に配置済み敵がいる場合 true。EnemyParamList パネルの表示制御に使用。</summary>
            public bool CharacterAtCursor = false;

            // --- StageProp 配置テンプレート ---
            public int StagePropPrefab    = 0;
            public int StagePropSize      = Constants.GRID_SIZE_MIN;
            public int StagePropTileIndex = 0;
            public int StagePropDirection = ( int ) Direction.BACK;
            public int SelectedStagePropParamIndex = 0;

            /// <summary>配置済み StageProp の (グリッドインデックス → StageEditOperations.StageProps のインデックス) マップ</summary>
            public Dictionary<int, int> GridIndexToStagePropListIndex = new Dictionary<int, int>();

            /// <summary>配置済み・ロード済み StageProp の (グリッドインデックス → StageProp) マップ。ビジュアル管理に使用。</summary>
            public Dictionary<int, StageProp> GridIndexToStageProp = new Dictionary<int, StageProp>();

            /// <summary>現在編集中の既存 StageProp のグリッドインデックス。EditExisting サブモードでのみ有効。</summary>
            public int EditingStagePropGridIndex = -1;

            /// <summary>グリッドインデックスから StageProp データを _refParams に読み込むコールバック。Controller が設定します。</summary>
            public Func<int, bool> TryLoadStagePropAtGridIndex = null;

            /// <summary>編集開始時に StageProp の占有タイルをアジャスターから除去するコールバック。Controller が設定します。</summary>
            public Action<int, int> UnregisterStagePropOccupied = null;

            /// <summary>キャンセル時に StageProp の占有タイルをアジャスターへ復元するコールバック。Controller が設定します。</summary>
            public Action<int, int> RestoreStagePropOccupied = null;

            /// <summary>グリッドカーソルのサイズを変更するコールバック。Controller が設定します。</summary>
            public Action<int> SetGridCursorSize = null;

            /// <summary>NewPlacement / EditExisting サブモード中は true。EditParam パネルの表示制御に使用。</summary>
            public bool StagePropSubModeActive = false;

            /// <summary>カーソル下に配置済み StageProp がある場合 true。StagePropParamList パネルの表示制御に使用。</summary>
            public bool StagePropAtCursor = false;

            public static readonly string[] StagePropParamNames =
            {
                "Prefab", "Size", "Tile_Index", "Direction"
            };

            public string GetStagePropParamDisplayString( int index )
            {
                return index switch
                {
                    0 => ( ( Frontier.Entities.STAGE_PROPS ) StagePropPrefab ).ToString(),
                    1 => StagePropSize.ToString(),
                    2 => StagePropTileIndex.ToString(),
                    3 => ( ( Direction ) StagePropDirection ).ToString(),
                    _ => "",
                };
            }

            // --- 背景(Skybox)グラデーション編集用(0-255) ---
            public int BgTopR    = Mathf.RoundToInt( StageBackgroundGradientController.DefaultTopColor.r    * 255f );
            public int BgTopG    = Mathf.RoundToInt( StageBackgroundGradientController.DefaultTopColor.g    * 255f );
            public int BgTopB    = Mathf.RoundToInt( StageBackgroundGradientController.DefaultTopColor.b    * 255f );
            public int BgMiddleR = Mathf.RoundToInt( StageBackgroundGradientController.DefaultMiddleColor.r * 255f );
            public int BgMiddleG = Mathf.RoundToInt( StageBackgroundGradientController.DefaultMiddleColor.g * 255f );
            public int BgMiddleB = Mathf.RoundToInt( StageBackgroundGradientController.DefaultMiddleColor.b * 255f );
            public int BgBottomR = Mathf.RoundToInt( StageBackgroundGradientController.DefaultBottomColor.r * 255f );
            public int BgBottomG = Mathf.RoundToInt( StageBackgroundGradientController.DefaultBottomColor.g * 255f );
            public int BgBottomB = Mathf.RoundToInt( StageBackgroundGradientController.DefaultBottomColor.b * 255f );
            public int SelectedBackgroundColorParamIndex = 0;

            public Color BgTopColor    => new Color( BgTopR    / 255f, BgTopG    / 255f, BgTopB    / 255f );
            public Color BgMiddleColor => new Color( BgMiddleR / 255f, BgMiddleG / 255f, BgMiddleB / 255f );
            public Color BgBottomColor => new Color( BgBottomR / 255f, BgBottomG / 255f, BgBottomB / 255f );

            /// <summary>
            /// ステージデータ(またはデフォルト値)から背景色編集用パラメータを同期します。
            /// </summary>
            public void AdaptBackgroundGradient( in Color topColor, in Color middleColor, in Color bottomColor )
            {
                BgTopR    = Mathf.RoundToInt( topColor.r    * 255f );
                BgTopG    = Mathf.RoundToInt( topColor.g    * 255f );
                BgTopB    = Mathf.RoundToInt( topColor.b    * 255f );
                BgMiddleR = Mathf.RoundToInt( middleColor.r * 255f );
                BgMiddleG = Mathf.RoundToInt( middleColor.g * 255f );
                BgMiddleB = Mathf.RoundToInt( middleColor.b * 255f );
                BgBottomR = Mathf.RoundToInt( bottomColor.r * 255f );
                BgBottomG = Mathf.RoundToInt( bottomColor.g * 255f );
                BgBottomB = Mathf.RoundToInt( bottomColor.b * 255f );
            }

            /// <summary>上段/中段/下段の3グループ。背景色編集は色ごとにまとめて行う(R/G/B個別ではない)。</summary>
            public static readonly string[] BackgroundColorParamNames = { "Top", "Middle", "Bottom" };

            /// <summary>指定グループの色を "(R, G, B)" 形式の文字列で返します。</summary>
            public string GetBackgroundColorParamDisplayString( int groupIndex )
            {
                return groupIndex switch
                {
                    0 => $"({BgTopR}, {BgTopG}, {BgTopB})",
                    1 => $"({BgMiddleR}, {BgMiddleG}, {BgMiddleB})",
                    _ => $"({BgBottomR}, {BgBottomG}, {BgBottomB})",
                };
            }

            /// <summary>
            /// 指定グループ(上段/中段/下段)へ、色をまとめて設定します。カラーピッカーでの一括編集用です。
            /// </summary>
            public void SetBackgroundColorGroup( int groupIndex, in Color color )
            {
                int r = Mathf.RoundToInt( color.r * 255f );
                int g = Mathf.RoundToInt( color.g * 255f );
                int b = Mathf.RoundToInt( color.b * 255f );

                switch( groupIndex )
                {
                    case 0: BgTopR    = r; BgTopG    = g; BgTopB    = b; break;
                    case 1: BgMiddleR = r; BgMiddleG = g; BgMiddleB = b; break;
                    case 2: BgBottomR = r; BgBottomG = g; BgBottomB = b; break;
                }
            }

            public static readonly string[] CharacterParamNames =
            {
                "Prefab", "Level", "Max_HP", "Atk", "Def", "Move_Range",
                "Jump_Force", "Min_Atk_Range", "Max_Atk_Range", "Skill_Gauge_Max", "Skill_Gauge_Recovery",
                "Think_Type", "Intercept_Type", "Intercept_Group_Id", "Init_Grid_Index", "Init_Dir",
                "Skill1", "Skill2", "Skill3", "Skill4",
                "Passive1", "Passive2"
            };

            /// <summary>
            /// 編集中の陣営のキャラクターのプレハブ一覧を取得します
            /// </summary>
            public GameObject[] GetCharacterPrefabs( PrefabRegistry prefabReg )
            {
                if( prefabReg == null ) { return null; }

                return EditingCharacterTag == CHARACTER_TAG.ALLY ? prefabReg.AllyPrefabs : prefabReg.EnemyPrefabs;
            }

            /// <summary>
            /// 指定のグリッドインデックスへキャラクターを置けるかを返します
            /// </summary>
            /// <param name="gridIndex">置く位置</param>
            /// <param name="ownGridIndex">配置済みのキャラクターを動かす場合は、その元の位置(そこは自身が占めているため置ける)</param>
            public bool CanPlaceCharacterAt( int gridIndex, int ownGridIndex = -1 )
            {
                if( gridIndex == ownGridIndex ) { return true; }
                if( GridIndexToCharacterListIndex.ContainsKey( gridIndex ) ) { return false; }

                return !( IsGridIndexBlocked?.Invoke( gridIndex ) ?? false );
            }

            /// <summary>
            /// キャラクターの各パラメータの編集範囲と参照先を、CharacterParamNames と同じ順で作成します
            /// (新規配置・既存の編集で共有します)
            /// </summary>
            public List<CharacterParamDescriptor> CreateCharacterParamDescriptors( PrefabRegistry prefabReg )
            {
                var prefabs     = GetCharacterPrefabs( prefabReg );
                int maxPrefab   = prefabs != null ? Mathf.Max( 0, prefabs.Length - 1 ) : 0;

                return new List<CharacterParamDescriptor>
                {
                    new CharacterParamDescriptor( 0, maxPrefab,   () => CharacterPrefab,              v => { CharacterPrefab = v; ClearUnequipableSkills(); } ),
                    new CharacterParamDescriptor( 1, 99,          () => CharacterLevel,               v => CharacterLevel               = v ),
                    new CharacterParamDescriptor( 1, 9999,        () => CharacterMaxHP,               v => CharacterMaxHP               = v ),
                    new CharacterParamDescriptor( 0, 999,         () => CharacterAtk,                 v => CharacterAtk                 = v ),
                    new CharacterParamDescriptor( 0, 999,         () => CharacterDef,                 v => CharacterDef                 = v ),
                    new CharacterParamDescriptor( 1, 10,          () => CharacterMoveRange,           v => CharacterMoveRange           = v ),
                    new CharacterParamDescriptor( 0, 10,          () => CharacterJumpForce,           v => CharacterJumpForce           = v ),
                    // 攻撃レンジは種別(Prefab)から自動で決まるため読み取り専用(Sub3/Sub4 は無効)
                    CharacterParamDescriptor.CreateReadOnly( () => CharacterMinAtkRange ),
                    CharacterParamDescriptor.CreateReadOnly( () => CharacterMaxAtkRange ),
                    new CharacterParamDescriptor( 1, 9999,        () => CharacterSkillGaugeMax,       v => CharacterSkillGaugeMax       = v ),
                    new CharacterParamDescriptor( 0, 999,         () => CharacterSkillGaugeRecovery,  v => CharacterSkillGaugeRecovery  = v ),
                    new CharacterParamDescriptor( 0, ( int ) ThinkingType.NUM - 1,  () => CharacterThinkType,  v => CharacterThinkType  = v ),
                    // InterceptType / InterceptGroupId は ThinkType が INTERCEPT の場合のみ有効(無効な間は PREV/NEXT で読み飛ばされる)
                    new CharacterParamDescriptor( 0, ( int ) InterceptType.NUM - 1, () => CharacterInterceptType, v => CharacterInterceptType = v ),
                    new CharacterParamDescriptor( 0, 99,          () => CharacterInterceptGroupId,    v => CharacterInterceptGroupId    = v ),
                    // InitGridIndex はカーソル位置から自動設定されるため読み取り専用(Sub3/Sub4 は無効)
                    CharacterParamDescriptor.CreateReadOnly( () => CharacterInitGridIndex ),
                    new CharacterParamDescriptor( 0, 3,           () => CharacterInitDir,             v => CharacterInitDir             = v ),
                    CreateActiveSkillDescriptor( 0 ),
                    CreateActiveSkillDescriptor( 1 ),
                    CreateActiveSkillDescriptor( 2 ),
                    CreateActiveSkillDescriptor( 3 ),
                    CreatePassiveSkillDescriptor( 0 ),
                    CreatePassiveSkillDescriptor( 1 ),
                };
            }

            /// <summary>
            /// 装備スキルの枠の編集項目を作成します。
            /// 未装備(NONE)は増減では選べません(外す場合は RemoveSelectedSkill を使います)
            /// </summary>
            private CharacterParamDescriptor CreateActiveSkillDescriptor( int slot )
                => new CharacterParamDescriptor( 0, ( int ) ActiveSkillID.NUM - 1, () => ( int ) CharacterSkills[slot], v => CharacterSkills[slot] = ( ActiveSkillID ) v,
                    v => ActiveSkillsData.IsEquipable( ( ActiveSkillID ) v, EditingCharacterType ) );

            /// <summary>
            /// パッシブスキルの枠の編集項目を作成します(未装備の扱いは CreateActiveSkillDescriptor と同じ)
            /// </summary>
            private CharacterParamDescriptor CreatePassiveSkillDescriptor( int slot )
                => new CharacterParamDescriptor( 0, ( int ) PassiveSkillID.NUM - 1, () => ( int ) CharacterPassives[slot], v => CharacterPassives[slot] = ( PassiveSkillID ) v,
                    v => PassiveSkillsData.IsEquipable( ( PassiveSkillID ) v, EditingCharacterType ) );

            public StageEditRefParams()
            {
                LoadSkills( new Status() );
            }

            /// <summary>
            /// 指定のステータスの装備スキルを複製して読み込みます(元の配列は書き換えません)
            /// </summary>
            public void LoadSkills( in Status status )
            {
                var copy = new Status
                {
                    EquipSkills     = ( ActiveSkillID[] ) status.EquipSkills?.Clone(),
                    PassiveSkills   = ( PassiveSkillID[] ) status.PassiveSkills?.Clone(),
                };
                copy.EnsureSkillSlots();

                CharacterSkills     = copy.EquipSkills;
                CharacterPassives   = copy.PassiveSkills;
            }

            /// <summary>
            /// 編集中の種別の条件では装備出来ないスキルを外し、空いた枠を詰めます(陣営・Prefab の変更時に使います)
            /// </summary>
            public void ClearUnequipableSkills()
            {
                var status              = EditingCharacterType;
                status.EquipSkills      = CharacterSkills;
                status.PassiveSkills    = CharacterPassives;
                status.RemoveUnequipableSkills();
            }

            /// <summary>選択中の項目が、スキルを装備している枠(外せる枠)かを返します</summary>
            public bool CanRemoveSelectedSkill()
            {
                if ( TryGetActiveSkillSlot( SelectedCharacterParamIndex, out int slot ) )  return CharacterSkills[slot] != ActiveSkillID.NONE;
                if ( TryGetPassiveSkillSlot( SelectedCharacterParamIndex, out slot ) )     return CharacterPassives[slot] != PassiveSkillID.NONE;
                return false;
            }

            /// <summary>選択中の枠のスキルを外し、以降の枠のスキルを前に詰めます</summary>
            public void RemoveSelectedSkill()
            {
                if ( TryGetActiveSkillSlot( SelectedCharacterParamIndex, out int slot ) )
                {
                    CharacterSkills[slot] = ActiveSkillID.NONE;
                    Status.PackSkillSlots( CharacterSkills, ActiveSkillsData.IsValidSkill, ActiveSkillID.NONE );
                }
                else if ( TryGetPassiveSkillSlot( SelectedCharacterParamIndex, out slot ) )
                {
                    CharacterPassives[slot] = PassiveSkillID.NONE;
                    Status.PackSkillSlots( CharacterPassives, PassiveSkillsData.IsValidSkill, PassiveSkillID.NONE );
                }
            }

            private bool TryGetActiveSkillSlot( int index, out int slot )
            {
                slot = index - ( int ) EditorCharacterParamTag.SKILL_1;
                return 0 <= slot && slot < CharacterSkills.Length;
            }

            private bool TryGetPassiveSkillSlot( int index, out int slot )
            {
                slot = index - ( int ) EditorCharacterParamTag.PASSIVE_1;
                return 0 <= slot && slot < CharacterPassives.Length;
            }

            /// <summary>編集中の種別(陣営・Prefab)のみを設定したステータス(装備条件の判定・種別ごとに決まる値の取得用)</summary>
            private Status EditingCharacterType => new Status { characterTag = EditingCharacterTag, PrefabIndex = CharacterPrefab };

            /// <summary>最小攻撃レンジ(編集中の種別から自動で決まる)</summary>
            public int CharacterMinAtkRange => EditingCharacterType.MinAttackRange;

            /// <summary>最大攻撃レンジ(編集中の種別から自動で決まる)</summary>
            public int CharacterMaxAtkRange => EditingCharacterType.MaxAttackRange;

            public int GetCharacterParamValue( int index )
            {
                if ( TryGetActiveSkillSlot( index, out int slot ) )  return ( int ) CharacterSkills[slot];
                if ( TryGetPassiveSkillSlot( index, out slot ) )     return ( int ) CharacterPassives[slot];

                return index switch
                {
                    ( int ) EditorCharacterParamTag.PREFAB         => CharacterPrefab,
                    ( int ) EditorCharacterParamTag.LEVEL          => CharacterLevel,
                    ( int ) EditorCharacterParamTag.MAX_HP         => CharacterMaxHP,
                    ( int ) EditorCharacterParamTag.ATK            => CharacterAtk,
                    ( int ) EditorCharacterParamTag.DEF            => CharacterDef,
                    ( int ) EditorCharacterParamTag.MOVE_RANGE     => CharacterMoveRange,
                    ( int ) EditorCharacterParamTag.JUMP_FORCE     => CharacterJumpForce,
                    ( int ) EditorCharacterParamTag.MIN_ATK_RANGE  => CharacterMinAtkRange,
                    ( int ) EditorCharacterParamTag.MAX_ATK_RANGE  => CharacterMaxAtkRange,
                    ( int ) EditorCharacterParamTag.SKILL_GAUGE_MAX  => CharacterSkillGaugeMax,
                    ( int ) EditorCharacterParamTag.SKILL_GAUGE_RECOVERY   => CharacterSkillGaugeRecovery,
                    ( int ) EditorCharacterParamTag.THINK_TYPE     => CharacterThinkType,
                    ( int ) EditorCharacterParamTag.INTERCEPT_TYPE => CharacterInterceptType,
                    ( int ) EditorCharacterParamTag.INTERCEPT_GROUP_ID => CharacterInterceptGroupId,
                    ( int ) EditorCharacterParamTag.INIT_GRID_INDEX => CharacterInitGridIndex,
                    ( int ) EditorCharacterParamTag.INIT_DIR       => CharacterInitDir,
                    _                                          => 0,
                };
            }

            /// <summary>
            /// パラメータの表示用文字列を返します。
            /// Prefab は ALLIES・ENEMIES(編集中の陣営の種別) の enum 名、InitDir は Direction の enum 名、Skill1~4 は ActiveSkillID の enum 名で返します。
            /// 現在の設定では無効なパラメータ(IsCharacterParamEnabled 参照)は "-" を返します。
            /// </summary>
            public string GetCharacterParamDisplayString( int index )
            {
                if ( !IsCharacterParamEnabled( index ) ) return "-";
                if ( index == ( int ) EditorCharacterParamTag.INTERCEPT_TYPE ) return ( ( InterceptType ) CharacterInterceptType ).ToString();
                if ( index == ( int ) EditorCharacterParamTag.PREFAB      ) return EditingCharacterTag == CHARACTER_TAG.ALLY ? ( ( ALLIES ) CharacterPrefab ).ToString() : ( ( ENEMIES ) CharacterPrefab ).ToString();
                if ( index == ( int ) EditorCharacterParamTag.THINK_TYPE  ) return ( ( ThinkingType ) CharacterThinkType ).ToString();
                if ( index == ( int ) EditorCharacterParamTag.INIT_DIR    ) return ( ( Direction ) CharacterInitDir ).ToString();
                if ( TryGetActiveSkillSlot( index, out int slot ) )  return CharacterSkills[slot].ToString();
                if ( TryGetPassiveSkillSlot( index, out slot ) )     return CharacterPassives[slot].ToString();
                return GetCharacterParamValue( index ).ToString();
            }

            /// <summary>
            /// 指定のパラメータを、編集中の陣営で扱うか(一覧に表示するか)を返します。
            /// 思考タイプ・迎撃の設定は敵の AI のための項目のため、味方では扱いません
            /// </summary>
            public bool IsCharacterParamShown( int index )
            {
                if ( EditingCharacterTag == CHARACTER_TAG.ENEMY ) return true;

                return index != ( int ) EditorCharacterParamTag.THINK_TYPE
                    && index != ( int ) EditorCharacterParamTag.INTERCEPT_TYPE
                    && index != ( int ) EditorCharacterParamTag.INTERCEPT_GROUP_ID;
            }

            /// <summary>
            /// 指定のパラメータが、現在の設定において有効(編集対象となる)かを返します。
            /// InterceptType は ThinkType が INTERCEPT の場合のみ、
            /// InterceptGroupId は更に InterceptType が GROUP の場合のみ有効です。
            /// スキルの2つ目以降の枠は、1つ前の枠が設定されている場合のみ有効です。
            /// </summary>
            public bool IsCharacterParamEnabled( int index )
            {
                if ( !IsCharacterParamShown( index ) ) return false;

                bool isIntercept = ( CharacterThinkType == ( int ) ThinkingType.INTERCEPT );

                if ( index == ( int ) EditorCharacterParamTag.INTERCEPT_TYPE )     return isIntercept;
                if ( index == ( int ) EditorCharacterParamTag.INTERCEPT_GROUP_ID ) return isIntercept && CharacterInterceptType == ( int ) InterceptType.GROUP;

                if ( TryGetActiveSkillSlot( index, out int slot ) )  return slot == 0 || CharacterSkills[slot - 1] != ActiveSkillID.NONE;
                if ( TryGetPassiveSkillSlot( index, out slot ) )     return slot == 0 || CharacterPassives[slot - 1] != PassiveSkillID.NONE;
                return true;
            }

            /// <summary>
            /// 指定のパラメータから direction(-1:前 / +1:次) の方向にある、最も近い有効なパラメータのインデックスを返します。
            /// 無効なパラメータは読み飛ばします。該当するものが無い場合は index をそのまま返します。
            /// </summary>
            public int FindEnabledCharacterParamIndex( int index, int direction )
            {
                for ( int i = index + direction; 0 <= i && i < ( int ) EditorCharacterParamTag.NUM; i += direction )
                {
                    if ( IsCharacterParamEnabled( i ) ) return i;
                }

                return index;
            }

            /// <summary>
            /// ステージデータの内容を適応させます
            /// </summary>
            /// <param name="stageData">参照するステージデータ</param>
            public void AdaptStageData( StageData stageData )
            {
                Row = stageData.TileRowNum;
                Col = stageData.TileColNum;
            }

            public void SetDeployableUnitsNum( int deployableUnitsNum )
            {
                MaxDeployableUnits = Math.Clamp( deployableUnitsNum, DEPLOYABLE_UNIT_MIN_NUM, DEPLOYABLE_UNIT_MAX_NUM );
            }
        }

        [Header("Prefabs")]
        [SerializeField]
        public GameObject[] tilePrefabs;
        [SerializeField]
        public GameObject cursorPrefab;
        [SerializeField]
        public GameObject stageFileLoaderPrefab;

        [Inject] private IUiSystem _uiSystem                    = null;
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private InputFacade _inputFcd                  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        private BattleCameraController _btlCamCtrl          = null;
        private StageEditorHandler _stageEditorHandler      = null;
        private StageEditorUI _stageEditorView              = null;
        private StageFileLoader _stageFileLoader            = null;
        private GridCursorController _gridCursorCtrl        = null;
        private GridCursorSizeAdjuster _sizeAdjuster        = null;
        private StageEditRefParams _refParams               = null;
        private Holder<string> _editFileName                = null;
        private InputGuidePresenter _inputGuideView         = null;
        private StageBackgroundGradientController _bgGradientCtrl = null;
        private StageEditMode _editMode                     = StageEditMode.EDIT_TILE;

        // 地形・StageProp・背景色の編集処理(戦闘デバッグのステージ編集と共有)
        private StageEditOperations _editOps = null;

        // 敵の配置・編集・削除の処理(戦闘デバッグのキャラクター編集と共有)
        private StageEditCharacterOperations _charOps = null;

        public Holder<string> EditFileName => _editFileName;

        /// <summary>
        /// 初期化します
        /// </summary>
        public override void Init()
        {
            LazyInject.GetOrCreate( ref _stageEditorView, () => _uiSystem.DebugUi.StageEditorView );
            LazyInject.GetOrCreate( ref _stageEditorHandler, () => _hierarchyBld.InstantiateWithDiContainer<StageEditorHandler>( false ) );
            LazyInject.GetOrCreate( ref _stageFileLoader, () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<StageFileLoader>( stageFileLoaderPrefab, true, false, "StageFileLoader" ) );
            LazyInject.GetOrCreate( ref _refParams, () => _hierarchyBld.InstantiateWithDiContainer<StageEditRefParams>( true ) );
            LazyInject.GetOrCreate( ref _editFileName, () => new Holder<string>( "NewStage" ) );
            LazyInject.GetOrCreate( ref _btlCamCtrl, () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<BattleCameraController>( _prefabReg.BattleCameraPrefab, true, true, typeof( BattleCameraController ).Name ) );
            LazyInject.GetOrCreate( ref _gridCursorCtrl, () => _hierarchyBld.InstantiateWithDiContainer<GridCursorController>( true ) );
            LazyInject.GetOrCreate( ref _sizeAdjuster,  () => _hierarchyBld.InstantiateWithDiContainer<GridCursorSizeAdjuster>( false ) );
            LazyInject.GetOrCreate( ref _bgGradientCtrl, () => _hierarchyBld.InstantiateWithDiContainer<StageBackgroundGradientController>( false ) );

            LazyInject.GetOrCreate( ref _inputGuideView, () => _hierarchyBld.InstantiateWithDiContainer<InputGuidePresenter>( false ) );
            LazyInject.GetOrCreate( ref _editOps, () => _hierarchyBld.InstantiateWithDiContainer<StageEditOperations>( false ) );
            LazyInject.GetOrCreate( ref _charOps, () => _hierarchyBld.InstantiateWithDiContainer<StageEditCharacterOperations>( false ) );

            _btlCamCtrl.Setup( false );
            _bgGradientCtrl.Setup();
            // InputFacade はシーンを跨いで永続化されるシングルトン。入力ガイドUIはこのシーンの IUiSystem に紐づくため渡し直す
            _inputFcd.Setup( _inputGuideView );
            _inputFcd.Init();           // 入力ファサードの初期化
            TileMaterialLibrary.Init(); // タイルマテリアルの初期化

            _editOps.Setup( tilePrefabs, _refParams, _gridCursorCtrl, _sizeAdjuster, _bgGradientCtrl );
            _charOps.Setup( _refParams, _sizeAdjuster );
            // StageProp の上には敵を置けないようにする(StageProp 側もキャラクターの上には置けない)
            _refParams.IsGridIndexBlocked = _sizeAdjuster.IsStagePropOccupied;

            _stageDataProvider.CurrentData = CreateDefaultStage();         // プロバイダーに登録
            _refParams.AdaptStageData( _stageDataProvider.CurrentData );    // 作成したステージデータの内容を参照パラメータに適応
            _editOps.ApplyStageBackground();
            _editOps.ApplyDeployableColoring();                            // 初期モード(EDIT_TILE)では配置可否グレーを表示しない

            _gridCursorCtrl.Init( 0 );
            _stageEditorView.Init( EditFileName );
            _stageFileLoader.Init( tilePrefabs );

            var editCallbacks               = _editOps.CreateCallbacks();
            editCallbacks.ToggleDeployable  = ToggleDeployable;
            _charOps.FillCallbacks( editCallbacks );

            _charOps.FollowTileGridResize( editCallbacks );     // 列数・行数を変えた際は、敵も同じ位置へ置き直す
            _stageEditorHandler.Init( _stageEditorView, editCallbacks, _editMode, OnEditModeChanged, SaveStage, LoadStage );
            _stageEditorHandler.Enter();

            // StageEditor では独自のオービットカメラ（StageEditorEditingState）でカメラを制御するため、
            // BattleCameraController は無効化して制御の競合を防ぐ（Camera 自体はプレハブが提供し続ける）。
            _btlCamCtrl.enabled = false;
        }

        public override void UpdateRoutine()
        {
            _stageEditorHandler.Update();

            UpdateTileVisual( _gridCursorCtrl.GetGridCursorX(), _gridCursorCtrl.GetGridCursorY() );
            _stageEditorView.UpdateModeText( _editMode, _refParams );
        }

        public override void LateUpdateRoutine()
        {
            _stageEditorHandler.LateUpdate();
        }

        /// <summary>
        /// 指定された位置のタイルの配置可能状態を切り替えます
        /// </summary>
        private void ToggleDeployable( EditActionContext context )
        {
            var data = _stageDataProvider.CurrentData;

            // 配置可能ユニット数の更新
            if( 0 < context.ExtraIntValues.Count )
            {
                data.SetMaxDeployableUnits( context.ExtraIntValues[0] );
            }

            if( context.X < 0 || context.Y < 0 ) { return; }   // タイルの位置が不正な場合は処理しない

            data.GetTile( context.X, context.Y ).StaticData().IsDeployable = !data.GetTile( context.X, context.Y ).StaticData().IsDeployable;
            data.GetTile( context.X, context.Y ).ApplyDeployableColor();
        }

        private void UpdateTileVisual(int x, int y)
        {
            // 選択中タイルの見た目の強調表示など
        }

        /// <summary>
        /// ステージを作成します
        /// </summary>
        private StageData CreateDefaultStage()
        {
            StageData stageData = _hierarchyBld.InstantiateWithDiContainer<StageData>( false );
            NullCheck.AssertNotNull( stageData, nameof(stageData) );
            stageData.Init( _refParams.MaxDeployableUnits, _refParams.Row, _refParams.Col );
            stageData.CreateDefaultTiles( tilePrefabs );
            stageData.SetBackgroundGradient( _refParams.BgTopColor, _refParams.BgMiddleColor, _refParams.BgBottomColor );

            return stageData;
        }

        /// <summary>
        /// エディットモードが切り替わった際に、表示とタイルの色味を切り替えます
        /// </summary>
        private void OnEditModeChanged( StageEditMode mode )
        {
            _editMode = mode;

            _stageEditorView.SwitchEditParamView( _editMode );   // モードに応じたパラメータを表示

            // 配置可否のグレー表示はキャラクターの配置可能タイルを編集するモードのときだけにする
            _editOps.ShowsDeployableColor = _editMode == StageEditMode.EDIT_CHARACTER_DEPLOYMENT_TILE;
            _editOps.ApplyDeployableColoring();
        }

        /// <summary>
        /// 現在のステージデータを保存します
        /// </summary>
        /// <param name="fileName"></param>
        /// <returns></returns>
        private bool SaveStage( string fileName )
        {
            if( !StageDataSerializer.Save( _stageDataProvider.CurrentData, fileName ) )
            {
                return false;
            }

            // 敵キャラクターデータを保存
            if( !EnemyDataSerializer.Save( new List<Frontier.Loaders.BattleFileLoader.CharacterDeployData>( _charOps.Characters ), fileName ) )
            {
                return false;
            }

            // StageProp データを保存
            if( !StagePropDataSerializer.Save( new List<StagePropDataSerializer.StagePropStatusData>( _editOps.StageProps ), fileName ) )
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// ステージを読み込みます
        /// </summary>
        /// <param name="fileName">読み込むステージのファイル名</param>
        /// <returns>読込の成否</returns>
        private bool LoadStage( string fileName )
        {
            if( !_stageFileLoader.Load( fileName ) )
            {
                return false;
            }

            _refParams.AdaptStageData( _stageDataProvider.CurrentData );    // ロード後に列・行数を同期
            _gridCursorCtrl.Init( 0 );  // グリッドカーソルの位置をタイル番号0の地点に合わせる
            _editOps.ApplyDeployableColoring(); // ロードしたタイルへ現在モードの色味を反映
            _editOps.ApplyStageBackground();    // 背景色を同期(未対応の古いステージデータの場合は既定配色にフォールバック)

            // 敵キャラクターデータをロード
            var loadedEnemies = EnemyDataSerializer.Load( fileName );
            if ( loadedEnemies != null )
            {
                _charOps.SetCharacters( loadedEnemies );
            }

            // StageProp データをロード
            var loadedProps = StagePropDataSerializer.Load( fileName );
            if ( loadedProps != null )
            {
                // StageFileLoader が生成したモデルを破棄してエディタ管理モデルと重複しないようにする
                _stageFileLoader.DestroySpawnedStagePropVisuals();
                _editOps.SetStageProps( loadedProps );
            }

            return true;
        }
    }
} // namespace Frontier.DebugTools.StageEditor

#endif // UNITY_EDITOR