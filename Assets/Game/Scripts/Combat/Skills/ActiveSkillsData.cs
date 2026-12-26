using Frontier.Entities;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.Combat
{
    /// <summary>
    /// 各スキルの実行内容の関数集合です
    /// </summary>
    static public class ActiveSkillsData
    {
        [System.Serializable]
        public struct Data
        {
            public string Name;                     // スキル名
            public SkillEquipCondition EquipCondition;  // 装備出来る種別(ジョブ)の条件
            public int Cost;                        // 使用コスト
            public int MoraleChange;                // 使用後の、使用者の陣営の士気の変動値(正の値で上昇、負の値で下降)。シーケンスを伴わないスキル(防衛線等の布石・自己バフ)には未対応
            public SituationType SituationType;     // 使用出来る場面(自フェーズ・その他のフェーズ)
            public ActionType ActionType;           // スキルタイプ
            public SkillBitFlag Flags;              // スキルフラグ
            public int Duration;                    // 効果時間（ターン数）
            public RangeShape RangeShape;           // レンジタイプ
            public int RangeValue;                  // レンジ範囲
            public bool IsAdjustableRange;          // レンジ調節可否
            public TargetingMode TargetingMode;     // レンジ内選択モード
            public int TargetingRange;              // レンジ内選択モードに用いる範囲値
            public bool IsMovingSkill;              // 移動を伴うスキルか否か
            public bool IsCooperative;              // 連携コマンドとして使用可能か
            public float AddAtkMag;                 // 攻撃力倍率加算値
            public float AddDefMag;                 // 防御力倍率加算値
            public int AddAtkNum;                   // 攻撃回数加算値
            public float Param1;                    // 汎用パラメータ1
            public float Param2;                    // 汎用パラメータ2
            public float Param3;                    // 汎用パラメータ3
            public float Param4;                    // 汎用パラメータ4
            public LocKey ExplainTextKey;           // スキル説明文のテキストキー

            /// <summary>
            /// 回復系のスキル(ActionType.HEAL)の回復量。汎用パラメータ1を用います
            /// </summary>
            public int HealAmount => ( int ) Param1;

            /// <summary>
            /// 布石のスキル(ActionType.GROUNDWORK)の効果量(防衛線は加算する移動コスト、罠はダメージ)。汎用パラメータ1を用います
            /// </summary>
            public int GroundworkPower => ( int ) Param1;

            /// <summary>
            /// 自陣営のHPを吸い取るスキル(SkillBitFlag.LIFE_DRAIN)が、1人から吸い取る量(最大HPをこの値で割った量)。汎用パラメータ1を用います
            /// </summary>
            public int LifeDrainMaxHpDivisor => ( int ) Param1;

            /// <summary>
            /// 自陣営のHPを吸い取るスキル(SkillBitFlag.LIFE_DRAIN)が、攻撃力1に変換するために必要なHPの量。汎用パラメータ2を用います
            /// </summary>
            public int LifeDrainHpPerAtk => ( int ) Param2;

            /// <summary>
            /// 相手を貫通する度に威力が下がるスキル(SkillBitFlag.PIERCE_FALLOFF)の、1体貫通する毎に下がる攻撃力倍率。汎用パラメータ1を用います
            /// </summary>
            public float PierceAtkMagFalloff => Param1;
        }

        // JsonUtility.FromJson()によるJSONデシリアライズでのみ値が設定されるフィールドのため、
        // C#コード上では代入箇所が無くCS0649(未割り当て)警告が出る。意図的なものとして抑制する。
#pragma warning disable 0649
        [System.Serializable]
        private struct FileData
        {
            public string Name;
            public string[] EquipablePlayers;   // 装備出来る味方の種別名(PLAYERS。"ALL"で全種別)
            public string[] EquipableEnemies;   // 装備出来る敵の種別名(ENEMIES。"ALL"で全種別)
            public int Cost;
            public int MoraleChange;
            public int SituationType;
            public int ActionType;
            public int Flags;
            public int Duration;
            public int RangeShape;
            public int RangeValue;
            public int IsAdjustableRange;
            public int TargetingMode;
            public int TargetingRange;
            public int IsMovingSkill;
            public int IsCooperative;
            public float AddAtkMag;
            public float AddDefMag;
            public int AddAtkNum;
            public float Param1;
            public float Param2;
            public float Param3;
            public float Param4;
            public string ExplainTextKey;
        }

        [System.Serializable]
        private class SkillDataContainer
        {
            public FileData[] ActiveSkillsData;
        }
#pragma warning restore 0649

        private const string ResourcesPath = "SkillData/ActiveSkillData";

        static public Data[] data = new Data[( int ) ActiveSkillID.NUM];
        // MEMO : 攻撃を受けた際に反応するパリィのような「リアクション型」のスキルのみを登録します。
        //        大半のスキルはリアクションを必要としないため、ここには登録しません(登録が無ければ通知処理自体が存在しません)。
        static public Dictionary<ActiveSkillID, Func<SkillNotifierBase>> ReactiveSkillNotifierFactory = null;
        static private readonly SkillActionBase sharedAction            = new SkillActionBase(null);    // 使いまわし前提のため静的読み取り専用

        // MEMO : データだけでは表現できない固有の手続き(移動・アニメーション制御等)を持つスキルのみを登録します。
        //        登録が無いスキルはsharedAction(汎用実装、Dataの数値を元にダメージ計算等を行う)を使用します。
        //        TargetingMode.PART_OF_RANGEのスキルはここには登録せず、_partOfRangeSkillActionFactoryに登録します。
        static private Dictionary<ActiveSkillID, Func<Character, List<CharacterKey>, HierarchyBuilderBase, SkillActionBase>> _skillActionFactory =
            new Dictionary<ActiveSkillID, Func<Character, List<CharacterKey>, HierarchyBuilderBase, SkillActionBase>>
            {
                { ActiveSkillID.DASH_SLASH,    ( owner, targets, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<DashSlashSA>( new object[] { owner, targets }, false ) },
                { ActiveSkillID.JUMP_SLASH,    ( owner, targets, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<JumpSlashSA>( new object[] { owner, targets }, false ) },
                { ActiveSkillID.NUISANCE_SWORD, ( owner, targets, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<NuisanceSwordSA>( new object[] { owner, targets }, false ) },
                { ActiveSkillID.TACHIKAZE,    ( owner, targets, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<TachikazeSA>( new object[] { owner, targets }, false ) },
            };

        // MEMO : TargetingMode.PART_OF_RANGEのスキルの実行処理です。生成する型をPartOfRangeSABase(の派生)に限定するため、別の表としています。
        //        登録が無い攻撃スキルはPartOfRangeAttackSAを使用します。攻撃以外のスキルは必ず登録してください(Load時に検証します)。
        //        引数のintは、対象選択で決定された範囲の中心のタイルです(指定が無い場合は-1)。
        static private Dictionary<ActiveSkillID, Func<Character, List<CharacterKey>, int, HierarchyBuilderBase, PartOfRangeSABase>> _partOfRangeSkillActionFactory =
            new Dictionary<ActiveSkillID, Func<Character, List<CharacterKey>, int, HierarchyBuilderBase, PartOfRangeSABase>>
            {
                { ActiveSkillID.HEAL,          ( owner, targets, centerTile, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<HealSA>( new object[] { owner, targets }, false ) },
                { ActiveSkillID.TRAP,          ( owner, targets, centerTile, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<TrapSA>( new object[] { owner, targets, centerTile }, false ) },
                { ActiveSkillID.TAUNT,         ( owner, targets, centerTile, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<TauntSA>( new object[] { owner, targets }, false ) },
                { ActiveSkillID.FIRE_BALL,     ( owner, targets, centerTile, hierarchyBld ) => hierarchyBld.InstantiateWithDiContainer<FireBallSA>( new object[] { owner, targets, centerTile }, false ) },
            };

        static ActiveSkillsData()
        {
            Load();
        }

        /// <summary>
        /// Resources/SkillData/SkillData.json からスキルデータを読み込みます。
        /// どのシーンから起動しても最初のアクセス時に一度だけ読み込まれ、以後はシーンを跨いで保持されます。
        /// </summary>
        static private void Load()
        {
            var asset = Resources.Load<TextAsset>( ResourcesPath );
            if ( asset == null )
            {
                Debug.LogWarning( $"[ActiveSkillsData] スキルデータが見つかりません: Resources/{ResourcesPath}.json" );
                return;
            }

            var container = JsonUtility.FromJson<SkillDataContainer>( asset.text );
            if ( container == null || container.ActiveSkillsData == null )
            {
                Debug.LogWarning( "[ActiveSkillsData] スキルデータの読み込みに失敗しました" );
                return;
            }

            int count = Mathf.Min( container.ActiveSkillsData.Length, data.Length );
            for ( int i = 0; i < count; ++i )
            {
                ApplyFileData( ref data[i], container.ActiveSkillsData[i] );
            }

            ValidatePartOfRangeSkillActions();
        }

        /// <summary>
        /// TargetingMode.PART_OF_RANGEのスキルが、PartOfRangeSABase(の派生)で実行されるように登録されているかを検証し、問題があればエラーを出力します。
        /// (TargetingModeはデータ側の値のため、データの変更で登録との食い違いが生じた場合に、起動直後に気付けるようにするため)
        /// </summary>
        static private void ValidatePartOfRangeSkillActions()
        {
            for( int i = 0; i < data.Length; ++i )
            {
                var skillID = ( ActiveSkillID ) i;
                if( !IsPartOfRangeSkill( skillID ) )
                {
                    if( _partOfRangeSkillActionFactory.ContainsKey( skillID ) )
                    {
                        Debug.LogError( $"[ActiveSkillsData] {skillID} はTargetingModeがPART_OF_RANGEではないため、_partOfRangeSkillActionFactoryではなく_skillActionFactoryに登録してください。" );
                    }
                    continue;
                }

                if( _skillActionFactory.ContainsKey( skillID ) )
                {
                    Debug.LogError( $"[ActiveSkillsData] {skillID} はTargetingModeがPART_OF_RANGEのため、_skillActionFactoryではなく_partOfRangeSkillActionFactoryに登録してください。" );
                }
                if( !_partOfRangeSkillActionFactory.ContainsKey( skillID ) && ActionType.ATTACK != data[i].ActionType )
                {
                    Debug.LogError( $"[ActiveSkillsData] {skillID} はTargetingModeがPART_OF_RANGEの攻撃以外のスキルのため、実行処理(PartOfRangeSABaseの派生)を_partOfRangeSkillActionFactoryに登録してください。" );
                }
            }
        }

        static private void ApplyFileData( ref Data data, in FileData fdata )
        {
            data.Name               = fdata.Name;
            data.EquipCondition     = new SkillEquipCondition( fdata.Name, fdata.EquipablePlayers, fdata.EquipableEnemies );
            data.Cost                = fdata.Cost;
            data.SituationType      = ( SituationType ) fdata.SituationType;
            data.ActionType          = ( ActionType ) fdata.ActionType;
            data.Flags               = ( SkillBitFlag ) fdata.Flags;
            data.MoraleChange        = fdata.MoraleChange;
            data.Duration            = fdata.Duration;
            data.RangeShape          = ( RangeShape ) fdata.RangeShape;
            data.RangeValue          = fdata.RangeValue;
            data.IsAdjustableRange   = ( 0 < fdata.IsAdjustableRange );
            data.TargetingMode      = ( TargetingMode ) fdata.TargetingMode;
            data.TargetingRange      = fdata.TargetingRange;
            data.IsMovingSkill       = ( 0 < fdata.IsMovingSkill );
            data.IsCooperative       = ( 0 < fdata.IsCooperative );
            data.AddAtkMag           = fdata.AddAtkMag;
            data.AddDefMag           = fdata.AddDefMag;
            data.AddAtkNum           = fdata.AddAtkNum;
            data.Param1              = fdata.Param1;
            data.Param2              = fdata.Param2;
            data.Param3              = fdata.Param3;
            data.Param4              = fdata.Param4;
            data.ExplainTextKey      = ParseExplainTextKey( fdata.ExplainTextKey );
        }

        // MEMO : ExplainTextKeyはJSON上では可読性のためキー名の文字列(例: "EXPL_SKILL_DASH_SLASH")で保持しており、
        //        他のenumフィールドのようなint格納とは意図的に統一していない。
        static private LocKey ParseExplainTextKey( string keyName )
        {
            if ( string.IsNullOrEmpty( keyName ) ) { return LocKey.None; }

            if ( Enum.TryParse<LocKey>( keyName, out var key ) ) { return key; }

            Debug.LogWarning( $"[ActiveSkillsData] ExplainTextKeyが不正です: {keyName}" );
            return LocKey.None;
        }

        /// <summary>
        /// スキルの通知処理のファクトリを構築します。
        /// ファクトリは生成に使うHierarchyBuilderを保持するため、戦闘シーンを読み込み直した場合(フィールドから2回目以降の戦闘、戦闘デバッグの再読込等)に
        /// 破棄済みのシーンのものを使い続けないよう、戦闘の準備のたびにその戦闘シーンのもので構築し直します
        /// </summary>
        static public void BuildSkillNotifierFactory( HierarchyBuilderBase hierarchyBld )
        {
            ReactiveSkillNotifierFactory = new Dictionary<ActiveSkillID, Func<SkillNotifierBase>>
            {
                { ActiveSkillID.PARRY, () => hierarchyBld.InstantiateWithDiContainer<ParrySkillNotifier>(false) },
            };
        }

        /// <summary>
        /// スキルの実行処理を生成します。
        /// TargetingMode.PART_OF_RANGEのスキルは、必ずPartOfRangeSABase(の派生)で実行します(登録が無い攻撃スキルはPartOfRangeAttackSA)
        /// </summary>
        /// <param name="centerTileIndex">対象選択で決定された範囲の中心のタイル(範囲の中心を用いるスキル(罠等)のみ必要。それ以外は-1)</param>
        static public SkillActionBase CreateSkillAction( ActiveSkillID skillID, Character owner, List<CharacterKey> targetCharaKeys, HierarchyBuilderBase hierarchyBld, int centerTileIndex = -1 )
        {
            if( IsPartOfRangeSkill( skillID ) )
            {
                if( _partOfRangeSkillActionFactory.TryGetValue( skillID, out var partOfRangeFactory ) )
                {
                    return partOfRangeFactory( owner, targetCharaKeys, centerTileIndex, hierarchyBld );
                }
                if( ActionType.ATTACK == data[( int ) skillID].ActionType )
                {
                    return hierarchyBld.InstantiateWithDiContainer<PartOfRangeAttackSA>( new object[] { owner, targetCharaKeys }, false );
                }

                Debug.LogError( $"[ActiveSkillsData] {skillID} の実行処理(PartOfRangeSABaseの派生)が登録されていないため、汎用の実行処理で代用します。" );
                return sharedAction;
            }

            // 通常攻撃として実行するスキルは、単独では通常攻撃のシーケンスで実行されるため(SequenceFacade.RegistSkillAction)、
            // ここに来るのは連携攻撃の一部として実行する場合のみ
            if( IsNormalAttackSkill( skillID ) )
            {
                return hierarchyBld.InstantiateWithDiContainer<NormalAttackSkillSA>( new object[] { owner, targetCharaKeys }, false );
            }

            return _skillActionFactory.TryGetValue( skillID, out var factory )
                ? factory( owner, targetCharaKeys, hierarchyBld )
                : sharedAction;
        }

        static public bool IsValidSkill( ActiveSkillID skillID )
        {
            return ActiveSkillID.NONE < skillID && skillID < ActiveSkillID.NUM;
        }

        /// <summary>
        /// 指定のキャラクターが、種別(ジョブ)の条件において指定スキルを装備出来るかを返します。無効なID(未装備枠)の場合はfalseを返します。
        /// </summary>
        static public bool IsEquipable( ActiveSkillID skillID, in Status status )
        {
            return IsValidSkill( skillID ) && data[( int ) skillID].EquipCondition.IsEquipable( status );
        }

        /// <summary>
        /// 味方のいずれかの種別が、指定スキルを装備出来るかを返します(falseの場合は敵専用のスキルです)
        /// </summary>
        static public bool IsEquipableByAnyPlayer( ActiveSkillID skillID )
        {
            return IsValidSkill( skillID ) && data[( int ) skillID].EquipCondition.IsEquipableByAnyPlayer;
        }

        /// <summary>
        /// 指定スキルの使用コストが、指定したスキルゲージ最大値以内であるかを返します。
        /// 最大値を超えるスキルはゲージを満タンにしても使用出来ません。無効なID(未装備枠)の場合はtrueを返します。
        /// </summary>
        static public bool IsCostWithinMaxSkillGauge( ActiveSkillID skillID, int maxSkillGauge )
        {
            if( !IsValidSkill( skillID ) ) { return true; }

            return data[( int ) skillID].Cost <= maxSkillGauge;
        }

        /// <summary>
        /// 対象を選択して、自軍(使用者自身を含む)に効果を与えるスキル(回復・強化)であるかを判定します
        /// </summary>
        static public bool IsAllyTargetSkill( ActiveSkillID skillID )
        {
            if( !IsTransitionSkill( skillID ) ) { return false; }

            var actType = data[( int ) skillID].ActionType;
            return actType == ActionType.HEAL || actType == ActionType.BUFF;
        }

        /// <summary>
        /// 指定のスキルを使用した後の、使用者の陣営の士気の変動値の合計を取得します(連携の場合は参加者全員分のスキルを指定します)
        /// </summary>
        static public int GetTotalMoraleChange( IEnumerable<ActiveSkillID> skillIDs )
        {
            int total = 0;
            foreach( var skillID in skillIDs ) { total += data[( int ) skillID].MoraleChange; }

            return total;
        }

        /// <summary>
        /// 使用をONにした後、対象の選択に遷移するスキルであるかを判定します。
        /// 対象を選ぶ(TargetingModeがNONEでない)スキルのうち、布石を除いたものが該当します(布石の対象選択は布石専用のステートで行います)
        /// </summary>
        static public bool IsTransitionSkill( ActiveSkillID skillID )
        {
            if( !IsValidSkill( skillID ) ) { return false; }

            var skillData = data[( int ) skillID];
            return TargetingMode.NONE != skillData.TargetingMode && ActionType.GROUNDWORK != skillData.ActionType;
        }

        /// <summary>
        /// 攻撃・防御の最中(攻撃の確認画面・防御スキルの選択画面)に使用をONにし、その戦闘に補正を加えるスキルであるかを判定します。
        /// 対象を選ばない(TargetingMode.NONE)スキルのうち、布石を除いたものが該当します
        /// </summary>
        static public bool IsCombatModifierSkill( ActiveSkillID skillID )
        {
            if( !IsValidSkill( skillID ) ) { return false; }

            var skillData = data[( int ) skillID];
            return TargetingMode.NONE == skillData.TargetingMode && ActionType.GROUNDWORK != skillData.ActionType;
        }

        /// <summary>
        /// 通常攻撃のシーケンス中の反応として効果を持つスキル(パリィ・カウンター等。ActionType.SPECIAL)であるかを判定します。
        /// スキルによる攻撃のシーケンスはこれらの反応を扱わないため、スキルによる攻撃を受ける場合には使用出来ません
        /// </summary>
        static public bool IsNormalAttackOnlySkill( ActiveSkillID skillID )
        {
            return IsValidSkill( skillID ) && ActionType.SPECIAL == data[( int ) skillID].ActionType;
        }

        /// <summary>
        /// 指定のスキルが、使用可能とするスキルの範囲に含まれるかを判定します
        /// </summary>
        static public bool IsInUseableSkillScope( UseableSkillScope scope, ActiveSkillID skillID )
        {
            switch( scope )
            {
                case UseableSkillScope.COMBAT_MODIFIER:         return IsCombatModifierSkill( skillID );
                case UseableSkillScope.SKILL_ATTACK_DEFENCE:    return IsCombatModifierSkill( skillID ) && !IsNormalAttackOnlySkill( skillID );
                default:                                        return true;
            }
        }

        /// <summary>
        /// NPCが使用する際に、前のフェーズの終了時点で使用を予約し、その範囲を予兆として表示する攻撃スキルであるかを判定します。
        /// 移動を伴う攻撃スキル(ダッシュ斬り・ジャンプ斬り等)と、一定の範囲(PART_OF_RANGE)・向きに沿った直線(DIRECTIONAL)を対象とする攻撃スキルが該当します。
        /// NPCはこれらのスキルを、予約を経ずにその場の判断で使用することはありません
        /// </summary>
        static public bool IsTelegraphedSkill( ActiveSkillID skillID )
        {
            if( !IsValidSkill( skillID ) ) { return false; }

            var skillData = data[( int ) skillID];
            if( ActionType.ATTACK != skillData.ActionType ) { return false; }

            return skillData.IsMovingSkill || IsPartOfRangeSkill( skillID ) || TargetingMode.DIRECTIONAL == skillData.TargetingMode;
        }

        /// <summary>
        /// 通常攻撃として実行するスキル(ダブルストライク等、通常攻撃の攻撃回数・倍率を変えるだけの攻撃スキル)であるかを判定します。
        /// 対象の選び方が通常攻撃と同じ(TargetingMode.NORMAL_ATTACK)で、移動を伴わない攻撃スキルが該当します
        /// (固有の手続きを持つスキル(_skillActionFactoryに登録したもの)は、その処理で実行するため除きます)。
        /// 該当するスキルは、スキルの効果を適用した上で、通常攻撃のシーケンスで実行します(SequenceFacade.RegistSkillAction参照)
        /// </summary>
        static public bool IsNormalAttackSkill( ActiveSkillID skillID )
        {
            if( !IsValidSkill( skillID ) ) { return false; }

            var skillData = data[( int ) skillID];
            return ActionType.ATTACK == skillData.ActionType && TargetingMode.NORMAL_ATTACK == skillData.TargetingMode && !skillData.IsMovingSkill &&
                   !_skillActionFactory.ContainsKey( skillID );
        }

        /// <summary>
        /// 範囲の一部(特定のタイルを中心に展開した範囲)を対象とするスキル(TargetingMode.PART_OF_RANGE)であるかを判定します
        /// </summary>
        static public bool IsPartOfRangeSkill( ActiveSkillID skillID )
        {
            return IsValidSkill( skillID ) && TargetingMode.PART_OF_RANGE == data[( int ) skillID].TargetingMode;
        }

        /// <summary>
        /// 使用者以外の自陣営のHPを吸い取り、その合計を攻撃力に変換するスキルであるかを判定します
        /// </summary>
        static public bool IsLifeDrainSkill( ActiveSkillID skillID )
        {
            return IsValidSkill( skillID ) && Methods.HasAnyFlag( data[( int ) skillID].Flags, SkillBitFlag.LIFE_DRAIN );
        }

        /// <summary>
        /// 直線状の攻撃が相手を貫通する度に、攻撃力倍率が下がるスキルであるかを判定します
        /// </summary>
        static public bool IsPierceFalloffSkill( ActiveSkillID skillID )
        {
            return IsValidSkill( skillID ) && Methods.HasAnyFlag( data[( int ) skillID].Flags, SkillBitFlag.PIERCE_FALLOFF );
        }

        /// <summary>
        /// 布石のスキルであるかを判定します
        /// </summary>
        static public bool IsGroundworkSkill( ActiveSkillID skillID )
        {
            return IsValidSkill( skillID ) && ActionType.GROUNDWORK == data[( int ) skillID].ActionType;
        }
    }
}