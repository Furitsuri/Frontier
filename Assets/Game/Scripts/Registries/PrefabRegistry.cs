using Frontier.Entities;
using Frontier.Sound;
using UnityEngine;
using UnityEngine.Serialization;

namespace Frontier.Registries
{
    /// <summary>
    /// プレハブ参照を一元管理するレジストリ。全シーンで同一の内容を共有するため
    /// MonoBehaviour ではなく ScriptableObject（単一アセット）として保持します。
    /// DI へは各 installer が Resources の "PrefabRegistry" アセットをバインドします。
    /// </summary>
    [CreateAssetMenu( fileName = "PrefabRegistry", menuName = "Frontier/PrefabRegistry" )]
    public class PrefabRegistry : ScriptableObject
    {
        [Header( "味方キャラクター" )]
        [FormerlySerializedAs( "_playerGameObjects" )]
        [SerializeField] private GameObject[] _allyGameObjects;

        [Header( "敵キャラクター" )]
        [SerializeField] private GameObject[] _enemyGameObjects;

        [Header( "第三勢力キャラクター" )]
        [SerializeField] private GameObject[] _otherGameObjects;

        [Header("ステージアセット")]
        [SerializeField] private GameObject[] _stagePropObjects;

        [Header( "Battle関連" )]
        [SerializeField] private GameObject _battleFileLoaderObject;    // BattleFileLoaderプレハブ
        [SerializeField] private GameObject _battleCameraObject;

        [Header( "Stage関連" )]
        [SerializeField] private GameObject _stageFileLoaderPrefab;     // StageFileLoaderプレハブ
        [SerializeField] private GameObject _gridMeshObject;            // GridMeshプレハブ
        [SerializeField] private GameObject _gridCursorObject;          // GridCursorプレハブ
        [SerializeField] private GameObject tileMeshObject;             // TileMeshプレハブ
        [SerializeField] private GameObject[] _tilePrefabs;             // タイルプレハブ配列
        [SerializeField] private GameObject[] _moveDirectionPrefabs;    // 移動方向プレハブ配列
        [SerializeField] private GameObject _groundMovePathAreaObject;  // 地上を移動するスキルの移動経路を、経路上のタイルの塗りの軌跡で示すプレハブ(AttackTelegraphAreaView。敵の予兆の表示から縁取りを除いたバリアント)
        [SerializeField] private GameObject _airMovePathObject;         // 空中を移動するスキルの移動経路を、山なりの軌道に沿って流れる点の軌跡で示すプレハブ(AirMovePathView)
        [FormerlySerializedAs( "_tileHighlightMarkerObject" )]
        [SerializeField] private GameObject _tileOutlineMarkerObject;   // 特定タイルの位置を外枠で示す汎用マーカープレハブ
        [SerializeField] private GameObject _attackTelegraphAreaObject; // NPCが予約した攻撃の範囲(予兆)を塗り+外周の縁取りで示すプレハブ
        [SerializeField] private GameObject _attackForecastLineObject;  // 敵対勢力からカーソル位置へ伸びる攻撃予告線プレハブ
        [SerializeField] private GameObject _tauntedAttackForecastLineObject;   // 挑発されている敵対勢力から、挑発しているキャラクターへ伸びる攻撃予告線プレハブ(色違い)
        [SerializeField] private GameObject _skillReservationLineObject;    // 連携予約をしたキャラクターから、その攻撃対象へ結ぶ連携予告線プレハブ(SkillReservationLine。色は連携のテーマカラーで染める)
        [SerializeField] private GameObject _operatingCharacterArrowObject;  // 移動操作中のキャラクターの頭上に表示する矢印プレハブ(OperatingCharacterArrow)
        [SerializeField] private GameObject _attackForecastIconObject;  // 攻撃予告線を伸ばしているキャラクターが画面から見切れている場合に表示する顔アイコン(UI)プレハブ
        [SerializeField] private Material _stageBackgroundGradientMaterial; // ステージ背景(Skybox)グラデーション用マテリアル
        [SerializeField] private Material _attackTelegraphRimMaterial;  // 移動を伴う攻撃を予約したキャラクターのモデルに重ねて、ふちを染めるマテリアル(Frontier/Character/RimLightOverlay)
        [SerializeField] private Material _skillReservationRimMaterial; // スキル攻撃を予約(連携予約)した味方キャラクターのモデルに重ねて、ふちを染めるマテリアル(Frontier/Character/RimLightOverlay)

        [Header( "アニマのドロップ関連" )]
        [SerializeField] private GameObject _animaDropObject;           // 倒した敵のタイルに落ちるアニマのプレハブ(AnimaDropView)

        [Header( "布石関連" )]
        [SerializeField] private GameObject _groundworkHoldLineAreaObject;  // 防衛線の範囲を示すプレハブ
        [SerializeField] private GameObject _groundworkBlockedAreaObject;   // 防衛線が重なり、敵が進入出来ない範囲を示すプレハブ
        [SerializeField] private GameObject _groundworkTauntAreaObject;     // 挑発の範囲を示すプレハブ
        [SerializeField] private GameObject _groundworkTrapAreaObject;      // 罠を仕掛けられる範囲を示すプレハブ
        [SerializeField] private GameObject _groundworkTrapObject;          // 仕掛けた罠のプレハブ

        [Header( "Effect関連" )]
        [SerializeField] public GameObject BuffCirclePrefab;            // バフサークル用プレハブ
        [SerializeField] public GameObject BuffAuraPrefab;              // バフオーラ用プレハブ
        [SerializeField] public GameObject CooperativeConvergingLinesPrefab; // 連携演出用集中線プレハブ
        [SerializeField] public GameObject HealEffectPrefab;            // 回復エフェクト用プレハブ(Timeline上のEffectEventMarkerで回復の適用タイミングを指定)
        [SerializeField] public GameObject TrapSetEffectPrefab;         // 罠を仕掛けるタイルに出すエフェクト用プレハブ(Timeline上のEffectEventMarkerで罠の設置タイミングを指定)
        [SerializeField] public GameObject TauntEffectPrefab;           // 挑発の対象に出すエフェクト用プレハブ(Timeline上のEffectEventMarkerで挑発状態の付与タイミングを指定)
        [SerializeField] public GameObject FireBallPrefab;              // 火球の弾のプレハブ(FireBallコンポーネントを持つ)
        [SerializeField] public GameObject FireBallExplosionEffectPrefab; // 火球の着弾時の爆発エフェクト用プレハブ(Timeline上のEffectEventMarkerでダメージのタイミングを指定)
        [SerializeField] public GameObject TachikazePrefab;             // 太刀風で飛ばす風圧のプレハブ(LinearBulletコンポーネントを持つ。進行方向はZ軸の正方向)
        [SerializeField] public GameObject LifeDrainEffectPrefab;       // HPを吸い取られる相手に出すエフェクト用プレハブ(Timeline上のEffectEventMarkerでHPを減らすタイミングを指定。吸い取った生気はParticleHomingで使用者へ引き寄せる)
        [SerializeField] public GameObject LifeDrainAbsorbEffectPrefab; // HPを吸い取っている間、使用者に出すエフェクト用プレハブ

        [Header( "効果音関連" )]
        [SerializeField] private SoundEffectData _noDamageSe;           // 攻撃が命中してもダメージを与えられなかった際の効果音(攻撃の種別によらず共通)
        [SerializeField] private SoundEffectData _healCastSe;           // 回復の発動時(回復エフェクトの再生開始時)の効果音。HealEffectPrefabの回復の適用タイミングへ向けて盛り上がる
        [SerializeField] private SoundEffectData _healApplySe;          // 回復を適用した瞬間(HealEffectPrefabのEffectEventMarker)の効果音
        [SerializeField] private SoundEffectData _fireBallLaunchSe;     // 火球を撃ち出した際の効果音
        [SerializeField] private SoundEffectData _fireBallExplosionSe;  // 火球が着弾して爆発した際の効果音(FireBallExplosionEffectPrefabの再生開始時)
        [SerializeField] private SoundEffectData _tachikazeSe;          // 太刀風を放った際の効果音
        [SerializeField] private SoundEffectData _tauntSe;              // 挑発の発動時の効果音。TauntEffectPrefabの挑発の適用タイミングに、2度目の打撃が重なる
        [SerializeField] private SoundEffectData _lifeDrainSe;          // 自陣営のHPを吸い取る際の効果音(LifeDrainEffectPrefabの再生開始時に1回のみ)
        [SerializeField] private SoundEffectData _buildUpSe;            // ビルドアップの発動時(自己バフの演出の表示時)の効果音
        [SerializeField] private SoundEffectData _guardSe;              // ガードの発動時(自己バフの演出の表示時)の効果音
        [SerializeField] private SoundEffectData _dashSlashDashSe;      // ダッシュ斬りで駆け出した際の効果音(踏み込み・足音・風切り)。最長の移動まで鳴り続け、着地した時点で消す
        [SerializeField] private SoundEffectData _dashSlashLandSe;      // ダッシュ斬りで着地した際の効果音(足で地面を擦って止まる音)
        [SerializeField] private SoundEffectData _playerPhaseStartSe;   // プレイヤーフェーズ開始演出の効果音(帯のはためき・剣を抜く音・太鼓)
        [SerializeField] private SoundEffectData _enemyPhaseStartSe;    // エネミーフェーズ開始演出の効果音(帯のはためき・低い軍太鼓2打)
        [SerializeField] private SoundEffectData[] _cooperativeVortexSes;   // 連携演出で、各キャラクターの渦巻きエフェクトの表示開始時の効果音。連携の何人目かの順に並べる(末尾の収束音だけを段々高くした音)。人数が要素数を超えた場合は最後の要素を使う
        [SerializeField] private SoundEffectData _attackTelegraphSe;    // 予兆を伴う攻撃を予約した際の合図の効果音(全キャラクター共通。予約するキャラクターが何体いても1回のみ鳴らす)
        [SerializeField] private SoundEffectData _animaStoreSe;         // 拾ったアニマを保存した際、獲得アニマの表示へ飛んでいく演出の効果音。末尾の音が、到達するタイミング(Constants.ANIMA_EFFECT_DURATION)に重なる
        [SerializeField] private SoundEffectData _uiCursorSe;           // メニュー等で選択項目を移動した際の操作音
        [SerializeField] private SoundEffectData _uiGridCursorSe;       // ステージ上のグリッドカーソル(タイル)を移動した際の操作音。頻繁に鳴るため控えめな音にする
        [SerializeField] private SoundEffectData _uiConfirmSe;          // 決定入力を受け付けた際の操作音
        [SerializeField] private SoundEffectData _uiCancelSe;           // キャンセル入力を受け付けた際の操作音

        [Header( "メニュー関連" )]
        [SerializeField] private GameObject _menuSelectMarkerObject;    // 選択中のメニュー項目の左側に表示するマークのプレハブ(MenuSelectMarker)

        [Header( "Option関連" )]
        [SerializeField] public GameObject SliderOptionItemPrefab;      // スライダー形式のオプション項目プレハブ
        [SerializeField] public GameObject ToggleOptionItemPrefab;      // トグル形式のオプション項目プレハブ
        [SerializeField] public GameObject ChoiceOptionItemPrefab;      // 選択肢形式のオプション項目プレハブ

        public GameObject[] StagePropPrefabs => _stagePropObjects;
        public GameObject[] AllyPrefabs => _allyGameObjects;
        public GameObject[] EnemyPrefabs => _enemyGameObjects;
        public GameObject[] OtherPrefabs => _otherGameObjects;
        public GameObject BattleFileLoaderPrefab => _battleFileLoaderObject;
        public GameObject BattleCameraPrefab => _battleCameraObject;
        public GameObject StageFileLoaderPrefab => _stageFileLoaderPrefab;
        public GameObject GridMeshPrefab => _gridMeshObject;
        public GameObject GridCursorPrefab => _gridCursorObject;
        public GameObject TileMeshPrefab => tileMeshObject;
        public GameObject[] TilePrefabs => _tilePrefabs;
        public GameObject[] MoveDirectionPrefabs => _moveDirectionPrefabs;
        public GameObject AirMovePathPrefab => _airMovePathObject;
        public GameObject GroundMovePathAreaPrefab => _groundMovePathAreaObject;
        public GameObject TileOutlineMarkerPrefab => _tileOutlineMarkerObject;
        public GameObject AttackTelegraphAreaPrefab => _attackTelegraphAreaObject;
        public GameObject GroundworkHoldLineAreaPrefab => _groundworkHoldLineAreaObject;
        public GameObject GroundworkBlockedAreaPrefab => _groundworkBlockedAreaObject;
        public GameObject GroundworkTauntAreaPrefab => _groundworkTauntAreaObject;
        public GameObject GroundworkTrapAreaPrefab => _groundworkTrapAreaObject;
        public GameObject GroundworkTrapPrefab => _groundworkTrapObject;
        public GameObject AnimaDropPrefab => _animaDropObject;
        public GameObject AttackForecastLinePrefab => _attackForecastLineObject;
        public GameObject TauntedAttackForecastLinePrefab => _tauntedAttackForecastLineObject;
        public GameObject SkillReservationLinePrefab => _skillReservationLineObject;
        public GameObject AttackForecastIconPrefab => _attackForecastIconObject;
        public GameObject OperatingCharacterArrowPrefab => _operatingCharacterArrowObject;
        public GameObject MenuSelectMarkerPrefab => _menuSelectMarkerObject;
        public Material StageBackgroundGradientMaterial => _stageBackgroundGradientMaterial;
        public Material AttackTelegraphRimMaterial => _attackTelegraphRimMaterial;
        public Material SkillReservationRimMaterial => _skillReservationRimMaterial;
        public SoundEffectData NoDamageSe => _noDamageSe;
        public SoundEffectData HealCastSe => _healCastSe;
        public SoundEffectData HealApplySe => _healApplySe;
        public SoundEffectData FireBallLaunchSe => _fireBallLaunchSe;
        public SoundEffectData FireBallExplosionSe => _fireBallExplosionSe;
        public SoundEffectData TachikazeSe => _tachikazeSe;
        public SoundEffectData TauntSe => _tauntSe;
        public SoundEffectData LifeDrainSe => _lifeDrainSe;
        public SoundEffectData BuildUpSe => _buildUpSe;
        public SoundEffectData GuardSe => _guardSe;
        public SoundEffectData DashSlashDashSe => _dashSlashDashSe;
        public SoundEffectData DashSlashLandSe => _dashSlashLandSe;
        public SoundEffectData PlayerPhaseStartSe => _playerPhaseStartSe;
        public SoundEffectData EnemyPhaseStartSe => _enemyPhaseStartSe;
        public SoundEffectData AttackTelegraphSe => _attackTelegraphSe;
        /// <summary>連携演出の渦巻きエフェクトの効果音を、連携の何人目か(0始まり)に応じて取得します。人数が登録数を超えた場合は最後のものを返します</summary>
        public SoundEffectData GetCooperativeVortexSe( int order )
        {
            if( null == _cooperativeVortexSes || 0 == _cooperativeVortexSes.Length ) { return null; }

            return _cooperativeVortexSes[Mathf.Clamp( order, 0, _cooperativeVortexSes.Length - 1 )];
        }
        public SoundEffectData AnimaStoreSe => _animaStoreSe;
        public SoundEffectData UiCursorSe => _uiCursorSe;
        public SoundEffectData UiGridCursorSe => _uiGridCursorSe;
        public SoundEffectData UiConfirmSe => _uiConfirmSe;
        public SoundEffectData UiCancelSe => _uiCancelSe;

        private void OnEnable()
        {
            ValidateCharacterTypeNum( _allyGameObjects, ( int ) ALLIES.NUM, nameof( ALLIES ) );
            ValidateCharacterTypeNum( _enemyGameObjects, ( int ) ENEMIES.NUM, nameof( ENEMIES ) );
        }

        /// <summary>
        /// キャラクターのプレハブの登録数が、種別のenumの数と一致しているかを検証します。
        /// 種別の番号(Status.PrefabIndex)はプレハブの並び順とenumの値の両方を指すため、食い違うとスキルの装備条件等が別の種別として判定されます
        /// (数が同じまま並び順だけが異なる場合は検出出来ません)
        /// </summary>
        private void ValidateCharacterTypeNum( GameObject[] prefabs, int typeNum, string enumName )
        {
            if( prefabs == null || prefabs.Length == typeNum ) { return; }

            Debug.LogError( $"[PrefabRegistry] キャラクターのプレハブの登録数({prefabs.Length})が、種別のenum {enumName} の数({typeNum})と一致していません。" );
        }
    }
}