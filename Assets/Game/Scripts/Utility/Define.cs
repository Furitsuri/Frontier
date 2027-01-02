using UnityEngine;

static public class Constants
{
    public const int INPUT_INDEX_MOUSE_LEFT_CLICK       = 0;
    public const int INPUT_INDEX_MOUSE_RIGHT_CLICK      = 1;
    public const int INPUT_INDEX_MOUSE_MIDDLE_CLICK     = 2;
    // 雇用候補に出来るユニット数
    public const int EMPLOYABLE_CHARACTERS_NUM = 10;
    // キャラクター選択の際に可視出来る味方のユニット数(必ず奇数とすること)
    public const int SHOWABLE_SELECTION_CHARACTERS_NUM = 5;
    // 雇用の際に可視出来る味方のユニット数(必ず奇数とすること)
    public const int RECRUIT_SHOWABLE_CHARACTERS_NUM = 5;
    // 配置の際に可視出来る味方のユニット数(必ず奇数とすること)
    public const int DEPLOYMENT_SHOWABLE_CHARACTERS_NUM = 5;
    // 味方、敵それぞれのキャラクター最大数
    public const int CHARACTER_MAX_NUM = 16;
    // 部隊(UserDomain.Members)に加入させられる最大人数
    public const int TROOP_MAX_MEMBERS = 20;
    // 部隊編集画面のキャラクターグリッドの列数(Content上のGridLayoutGroup.constraintCountと一致させること)
    public const int TROOP_EDIT_GRID_COLUMNS = 5;
    // 部隊編集画面のキャラクターグリッドで、スクロールなしに同時表示する行数
    public const int TROOP_EDIT_VISIBLE_ROWS = 2;
    // 部隊編集画面のグリッドが選択中の行に追従してスクロールする際のアニメーション時間(秒)
    public const float TROOP_EDIT_SCROLL_DURATION = 0.15f;
    // 雇用/解雇完了確認画面へ入る際・戻る際のグリッド絞り込み・パラメータパネル移動アニメーション時間(秒)
    public const float TROOP_EDIT_FOCUS_ANIM_DURATION = 0.1f;
    // キャラクターが装備出来るアクティブスキル(戦闘中に能動的に使用するスキル)の最大数
    public const int EQUIPABLE_ACTIVE_SKILL_MAX_NUM = 4;
    // キャラクターが装備出来るパッシブスキル(装備しているだけで常時効果を持つスキル)の最大数
    public const int EQUIPABLE_PASSIVE_SKILL_MAX_NUM = 2;
    // キャラクターレベルの最大値
    public const int MAX_LEVEL = 99;
    // 敵を撃破した際に獲得するアニマのうち、敵のレベルに応じた分の、そのレベルに至るまでのアニマの総量(Status.TotalAnima)に対する割合
    public const float ENEMY_ANIMA_REWARD_RATE = 0.5f;
    // Status.StatusPoint(未使用の成長ポイント)の最大値
    public const int STATUS_POINT_MAX = 999;
    // キャラクターのスキルゲージの最大数
    public const int SKILL_GAUGE_MAX = 10;
    // 戦闘中の陣営ごとの士気の最大値(最小値は0)
    public const int MORALE_MAX = 100;
    // 戦闘開始時の士気の値
    public const int MORALE_INITIAL = 50;
    // 士気レベルの最大値(最小値は0)
    public const int MORALE_LEVEL_MAX = 4;
    // 士気レベルが1、2、3、4になる士気の値(先頭の値未満、つまり士気が0の場合はレベル0)
    static public readonly int[] MORALE_LEVEL_THRESHOLDS = new int[MORALE_LEVEL_MAX] { 1, 34, 67, 100 };
    // 士気レベル(0～MORALE_LEVEL_MAX)ごとの、1回の連携に参加出来る最大人数(発動するキャラクターを含む)
    static public readonly int[] MORALE_COOPERATIVE_MAX_PARTICIPANTS = new int[MORALE_LEVEL_MAX + 1] { 2, 3, 4, 5, 5 };
    // 1グリッドに隣接するグリッドの最大数
    public const int NEIGHBORING_GRID_MAX_NUM = 4;
    // 経路探索におけるルートインデックス最大保持数
    public const int DIJKSTRA_ROUTE_INDEXS_MAX_NUM = 255;
    // キャラクターカメラのデフォルトのレイヤーマスク番号
    public const int LAYER_MASK_INDEX_CHARACTER     = 3;
    // 配置フェーズにおいて、グリッドカーソルで選択したキャラクターカメラのレイヤーマスク番号
    public const int LAYER_MASK_INDEX_DEPLOYMENT_GRID   = 6;
    // 配置フェーズにおいて、配置候補をでフォーカスしたキャラクターカメラのレイヤーマスク番号
    public const int LAYER_MASK_INDEX_DEPLOYMENT_FOCUS  = 7;
    // 戦闘フェーズにおけるプレイヤーカメラのレイヤーマスク番号
    public const int LAYER_MASK_INDEX_ALLY              = 8;
    // 戦闘フェーズにおけるエネミーカメラのレイヤーマスク番号
    public const int LAYER_MASK_INDEX_ENEMY             = 9;
    // 戦闘フェーズにおけるステータス画面のレイヤーマスク番号
    public const int LAYER_MASK_INDEX_CHARACTER_STATUS = 11;
    // ステージに設定可能なタイルの最小数(横軸)
    public const int TILE_ROW_MIN_NUM       = 5;
    // ステージに設定可能なタイルの最小数(縦軸)
    public const int TILE_COLUMN_MIN_NUM    = 5;
    // ステージに設定可能なタイルの最大数(横軸)
    public const int TILE_ROW_MAX_NUM       = 25;
    // ステージに設定可能なタイルの最大数(縦軸)
    public const int TILE_COLUMN_MAX_NUM    = 25;
    // ステージに設定可能なユニット配置最小数
    public const int DEPLOYABLE_UNIT_MIN_NUM = 1;
    // ステージに設定可能なユニット配置最大数
    public const int DEPLOYABLE_UNIT_MAX_NUM = 10;
    // ステージに設定可能なユニット配置デフォルト数
    public const int DEPLOYABLE_UNIT_DEFAULT_NUM = 5;
    // ジャンプ動作が必要と判定する高低差
    public const int NEED_JUMP_HEIGHT_DIFFERENCE = 1;
    // ステータス異常のビットフラグにおいて、カテゴリーの区切りとなるビット数
    public const int STATUS_EFFECT_CATEGORY_BIT = 8;
    // 雇用フェーズにおいて、キャラクターの雇用コストを計算する際に用いる各パラメータ毎の係数
    public const int COEFFICIENT_RECRUIT_COST_LV = 10;
    public const int COEFFICIENT_RECRUIT_COST_HP = 1;
    public const int COEFFICIENT_RECRUIT_COST_ATK = 1;
    public const int COEFFICIENT_RECRUIT_COST_DEF = 1;
    public const int COEFFICIENT_RECRUIT_COST_SKILL_GAUGE_MAX   = 5;
    public const int COEFFICIENT_RECRUIT_COST_SKILL_GAUGE_RECOV = 8;

    // グリッドサイズ（カーソル・エンティティスケール共通の値域）
    public const int GRID_SIZE_MIN = 1;
    public const int GRID_SIZE_MAX = 3;
    // タイルの一辺の長さ(タイルはすべて正方形)
    public const float TILE_SIZE = 1.0f;
    // タイルの厚みの最小値
    public const float TILE_MIN_THICKNESS   = 0.01f;
    // タイルの高さの最大値
    public const float TILE_MAX_HEIGHT      = 5.0f;
    // ステージエディターでタイルの高さを増減する際の刻み幅
    public const float TILE_HEIGHT_EDIT_STEP = 0.25f;
    // タイルのY座標に加算する補正値
    public const float ADD_TILE_POS_Y       = 0.02f;
    // 水タイルの見た目を通常タイルより少しだけ低く沈ませる量（見た目のみ。論理高さは変えない）
    public const float WATER_VISUAL_HEIGHT_OFFSET = 0.12f;
    // 水タイル上のキャラクターの立ち位置Yに加算する補正値（負=水に浸かって沈む）
    public const float WATER_CHARA_STAND_HEIGHT_OFFSET = -0.35f;
    // グリッドカーソルのY座標に加算する補正値
    public const float GRID_CURSOR_OFFSET_Y = 0.03f;
    // カメラの注視点を遮るタイルを網点状に抜く処理(TileOcclusionFader)の各種パラメータ
    // 遮蔽判定に用いる、注視点からの高さ(足元・胴・頭付近)。いずれかへの視線を遮るタイルを抜く
    static public readonly float[] TILE_OCCLUSION_SAMPLE_HEIGHTS = { 0.1f, 0.8f, 1.6f };
    // 画面上で抜く円の中心とする、注視点からの高さ
    public const float TILE_OCCLUSION_FOCUS_HEIGHT       = 0.6f;
    // 画面上で抜く円の半径と、縁をなだらかにする幅(いずれも画面の高さに対する割合)
    public const float TILE_OCCLUSION_RADIUS             = 0.2f;
    public const float TILE_OCCLUSION_EDGE_SOFTNESS      = 0.08f;
    // 円の中心で抜くピクセルの割合(1で完全に穴が開く)
    public const float TILE_OCCLUSION_MAX_STRENGTH       = 0.75f;
    // 抜き始め/抜き終わりにかける秒数
    public const float TILE_OCCLUSION_FADE_DURATION      = 0.2f;
    // 配置フェーズにおけるキャラクターの配置前座標
    public const float DEPLOYMENT_CHARACTER_SPACING_X   = 50f;
    public const float DEPLOYMENT_CHARACTER_OFFSET_Y    = 0f;
    public const float DEPLOYMENT_CHARACTER_OFFSET_Z    = -1000f;
    // キャラクター選択フェーズにおけるキャラクターの配置前座標
    public const float CHARACTER_SELECTION_SPACING_X    = 50f;
    public const float CHARACTER_SELECTION_OFFSET_Y     = 0f;
    public const float CHARACTER_SELECTION_OFFSET_Z     = -1000f;
    // 解雇画面(RecruitDismissState)におけるキャラクターの配置前座標。
    // RecruitScene内ではCHARACTER_SELECTION_OFFSET_Zに雇用候補キャラクターが同時に待機しているため、
    // 同じZ座標を使うとオフスクリーン上で座標が重なり、カメラに複数キャラクターが映り込んでしまう。
    // そのため別のZ座標を用いて待機エリアそのものを分離する。
    public const float DISMISS_CHARACTER_OFFSET_Z       = -2000f;
    // キャラクター編集画面でL1/R1切替時にパラメータパネルの3Dモデルをスライドさせる際の所要時間(秒)
    public const float CHARACTER_PARAM_PORTRAIT_SLIDE_DURATION = 0.25f;
    // 配置フェーズにおいて表示するキャラクター画像のX座標オフセット値
    public const float DEPLOYMENT_CHARACTER_IMAGE_OFFSET_X = 180f;
    // キャラクターの移動速度
    public const float CHARACTER_MOVE_SPEED = 6.5f;
    // キャラクターの高速移動時の移動速度レート
    public const float CHARACTER_MOVE_HIGH_SPEED_RATE = 3.0f;
    // キャラクターの回転速度
    public const float CHARACTER_ROT_SPEED = 10f;
    // キャラクターの回転終了閾値
    public const float CHARACTER_ROT_THRESHOLD = 3f;
    // 向きがグリッドの縦軸・横軸に沿っているとみなす角度の差(向き直りはCHARACTER_ROT_THRESHOLD以内で完了扱いとなるため、それより大きくすること)
    public const float AXIS_ALIGNED_ANGLE_THRESHOLD = 5f;
    // キャラクターの向き判定を行う際に許容する角度誤差
    public const float CHARACTER_ANGLE_THRESHOLD_DEGREES = 5f;
    // プレイヤーの移動操作時、目標座標に対し入力を受け付けられるグリッドサイズの割合
    public const float ACCEPTABLE_INPUT_TILE_SIZE_RATIO = 0.33f;
    // ジャンプ動作時に対象のタイル位置が相対的に正のY座標に存在する場合に加速度に対して加算する値
    public const float JUMP_POSITIVE_Y_ACCELERATION = 10f;
    // ジャンプ動作時に対象のタイル位置が相対的に負のY座標に存在する場合の垂直方向の初速度
    public const float JUMP_NEGATIVE_Y_VELOCITY = 3f;
    // スキルジャンプ時に、出発点・着地点のうち高い方からさらに上乗せする頂点高さ
    public const float JUMP_SKILL_PEAK_HEIGHT = 1.0f;
    // 敵が移動範囲を表示した後、実際に移動するまでの待ち時間
    public const float ENEMY_SHOW_MOVE_RANGE_TIME = 0.35f;
    public const float STAGE_EDITOR_CONFIRM_WIN_WIDTH   = 400f;
    public const float STAGE_EDITOR_CONFIRM_WIN_HEIGHT  = 280f;
    public const float STAGE_EDITOR_NOTIFY_WIN_WIDTH    = 400f;
    public const float STAGE_EDITOR_NOTIFY_WIN_HEIGHT   = 180f;
    // StageEditor のオービットカメラ設定（注視点=グリッドカーソルを中心に回り込む）
    public const float STAGE_EDITOR_CAMERA_DISTANCE      = 7.07f;   // 注視点からの距離(オービット半径) ≒ |offset(0,5,-5)|
    public const float STAGE_EDITOR_CAMERA_YAW_DEFAULT   = 0f;      // 初期の水平角(Y軸回り)
    public const float STAGE_EDITOR_CAMERA_PITCH_DEFAULT = 45f;     // 初期の上下角(X軸回り)。offset(0,5,-5)相当
    public const float STAGE_EDITOR_CAMERA_PITCH_MIN     = 30f;     // 上下角の下限
    public const float STAGE_EDITOR_CAMERA_PITCH_MAX     = 80f;     // 上下角の上限
    public const float STAGE_EDITOR_CAMERA_ROT_SPEED     = 3f;      // 入力に対する回転速度係数
    // 自身にバフをかける処理の待ち時間
    public const float SELF_BUFF_DISP_NAME_TIME = 0.5f;
    public const float SELF_BUFF_EXE_TIME = 0.75f;
    // 回復系のスキルの演出の待ち時間(回復の適用タイミングはエフェクトのTimeline上のEffectEventMarkerで設定)
    public const float HEAL_SKILL_END_WAIT_TIME     = 0.2f;     // 回復エフェクトの再生完了後、スキルを終了するまで
    // 攻撃時に向きを定める際の待ち時間
    public const float ATTACK_ROTATIION_TIME = 0.2f;
    // 複数回攻撃で次の弾を撃った際に、直前の弾の発射音を消すまでの時間(秒)
    public const float BULLET_FIRE_SE_FADE_TIME             = 0.08f;
    // 攻撃時に相手に近接するまでの時間
    public const float ATTACK_CLOSING_TIME = 0.55f;
    // 攻撃後に相手から距離を取るまでの時間
    public const float ATTACK_DISTANCING_TIME = 0.23f;
    // スキルの使用時に、スキル名を表示する時間(秒)
    public const float SKILL_NAME_DISPLAY_TIME = 0.85f;
    // 攻撃シーケンスにおける待ち時間
    public const float ATTACK_SEQUENCE_WAIT_TIME = 0.75f;
    // 攻撃シーケンスにおける攻撃開始までの待ち時間
    public const float ATTACK_SEQUENCE_WAIT_ATTACK_TIME = 0.5f;
    // 攻撃シーケンスにおける終了待ち時間
    public const float ATTACK_SEQUENCE_WAIT_END_TIME = 0.95f;
    // 攻撃・スキルで倒した対象の死亡アニメーションの完了を待つ時間の上限(秒)。
    // 死亡アニメーションが別のアニメーションに上書きされる等で完了を検知出来ない場合に、シーケンスが終わらなくなることを防ぐ
    public const float DIE_ANIMATION_WAIT_TIMEOUT = 5.0f;
    // 防衛線が重なって敵が進入出来ないタイルの、経路探索上のコスト(1ターンの移動では越えられない大きさとする)
    public const int GROUNDWORK_BLOCKED_TILE_PATH_COST = 1000;
    // 連携としてスキルを実行する際に、スキル本来のコストへ上乗せされるスキルゲージの消費量(参加キャラクター1人あたり)の基準値。
    // 実際の上乗せ量は部隊全体に効果のあるアイテムによって増減するため、CooperativeSkillRules.GetSurcharge() から取得すること。
    // 連携予約(QUEUE)では予約時点では消費せず、実際に連携として実行された場合のみ消費する(単独で実行された・予約が潰れた場合は消費しない)
    public const int COOPERATIVE_SKILL_SURCHARGE = 1;
    // 連携演出(渦巻きエフェクト)の1キャラクターあたりの表示時間
    public const float COOPERATIVE_VORTEX_DURATION = 1.0f;
    // 連携演出(渦巻きエフェクト)において、次のキャラクターの表示を開始するタイミング(表示時間に対する割合)
    public const float COOPERATIVE_VORTEX_NEXT_START_RATE = 0.9f;
    // 連携演出(渦巻きエフェクト)における1人目の初期スケール(等倍)
    public const float COOPERATIVE_VORTEX_BASE_SCALE = 1.0f;
    // 連携演出(渦巻きエフェクト)において、キャラクター1人ごとに初期スケールへ加算する量
    public const float COOPERATIVE_VORTEX_SCALE_STEP = 0.2f;
    // アニマ獲得エフェクト(倒した位置からUIへ吸い込まれる演出)の所要時間
    public const float ANIMA_EFFECT_DURATION = 0.6f;
    // アニマ獲得エフェクトにおいて、球ごとに開始タイミングをずらす間隔
    public const float ANIMA_EFFECT_ORB_STAGGER = 0.08f;
    // アニマ獲得エフェクトの軌道が描く弧の高さ(UIローカル座標単位)
    public const float ANIMA_EFFECT_ARC_HEIGHT = 60f;
    // アニマ加算時に表示するポップアップ("+10"等)の表示時間。ステージクリア時は、この表示が
    // 全て終わってから「STAGE CLEAR」演出を開始する
    public const float ANIMA_ADDED_VALUE_POPUP_DURATION = 0.5f;
    // アニマ加算ポップアップが複数同時に表示される場合の、1件あたりのY軸方向のスタック間隔(UIローカル座標単位)
    public const float ANIMA_ADDED_VALUE_POPUP_STACK_SPACING = 32f;
    // 毒ダメージの割合
    public const float POISON_DAMAGE_RATE = 0.1f;
    // 方向に対する入力について、最後に入力操作を行ってから、次のキー操作が有効になるまでのインターバル時間
    public const float GRID_DIRECTION_INPUT_INTERVAL    = 0.13f;
    public const float MENU_DIRECTION_INPUT_INTERVAL    = 0.23f;
    public const float CONFIRM_INPUT_INTERVAL           = 0.0f;
    // 方向キーを押しっぱなしにした際、リピート入力(インターバル間隔での連続受付)が始まるまでの遅延時間の既定値
    // (実際の値は Resources/Config/InputRepeatConfig アセットでInspectorから調整する。本定数はアセット未設置時のフォールバック)
    public const float DIRECTION_INPUT_REPEAT_DELAY     = 0.8f;
    // パッドの右スティックを倒し切った状態で、1秒あたりマウスホイール何目盛り分のスクロール入力として扱うか
    public const float PAD_SCROLL_INPUT_PER_SECOND      = 6f;
    // 上記のうち、ステージ上のグリッドカーソルの移動に用いる遅延時間の既定値(同様にInputRepeatConfigで調整する)
    public const float GRID_CURSOR_INPUT_REPEAT_DELAY   = 0.3f;
    public const float CANCEL_INPUT_INTERVAL            = 0.0f;
    public const float OPTIONAL_INPUT_INTERVAL          = 0.0f;
    // StageEditorでパラメータ値を押しっぱなしで増減させる際のインターバル時間
    public const float STAGE_EDITOR_VALUE_REPEAT_INTERVAL = 0.1f;
    public const float GUIDE_TEXT_MIN_SIZE              = 10f;
    public const float GUIDE_TEXT_MAX_SIZE              = 20f;
    // ツールチップウィンドウを表示する際に用いるスペース
    public const float TOOLTIP_WINDOW_SPACE_X = 10f;
    public const float TOOLTIP_WINDOW_SPACE_Y = 0f;
    // ツールチップウィンドウと画面端・入力ガイドとの間に最低限空ける余白
    public const float TOOLTIP_WINDOW_SCREEN_MARGIN = 10f;
    // ステータス画面のカーソルを左右に移す際、位置が同じとみなす許容差(同じ列・同じ行の判定に用いる)
    public const float STATUS_CURSOR_POSITION_TOLERANCE = 1f;
    // 入力ガイドにおけるスプライトテキスト間の幅
    public const float SPRITE_TEXT_SPACING_ON_KEY_GUIDE = 10f;
    // キャラクターのスナップショット撮影時の位置
    public const float ENTITY_SNAPSHOT_CHARACTER_SNAP_POS_X = 0f;
    public const float ENTITY_SNAPSHOT_CHARACTER_SNAP_POS_Y = 1000f;
    public const float ENTITY_SNAPSHOT_CHARACTER_SNAP_POS_Z = 0f;
    // キャラクターの顔アイコン用スナップショットの一辺の長さ(ピクセル)
    public const int CHARACTER_PORTRAIT_SNAPSHOT_SIZE = 128;

    public const float COMBAT_POS_LENGTH_FROM_CENTER = 2.0f;

    // キャラクター頭上に常時表示するHPゲージの下地(黒)の幅・高さ(UIローカル座標単位)
    public const float HP_GAUGE_WIDTH  = 60f;
    public const float HP_GAUGE_HEIGHT = 8f;
    // ゲージバー(満タン時)の下地に対する大きさの比率。19/20とすることで、満タン時も下地がわずかに見える
    public const float HP_GAUGE_FILL_SIZE_RATIO = 19f / 20f;
    // ゲージ角の丸みの半径(下地の高さに対する比率)
    public const float HP_GAUGE_CORNER_RADIUS_RATIO = 0.35f;
    // HPゲージを表示するキャラクター座標からの頭上オフセット
    public const float HP_GAUGE_WORLD_OFFSET_Y = 1.7f;
    // HPゲージの色(キャラクタータグ別: 味方=青、エネミー=赤、その他=緑)。減少分は下地の黒がそのまま見える
    static public readonly Color HP_GAUGE_COLOR_ALLY   = new Color( 0.25f, 0.55f, 1f );
    static public readonly Color HP_GAUGE_COLOR_ENEMY  = new Color( 0.9f, 0.2f, 0.2f );
    static public readonly Color HP_GAUGE_COLOR_OTHER  = new Color( 0.3f, 0.8f, 0.35f );
    // 攻撃対象選択中、ゲージ(HP・士気)の予測変動分の点滅速度(アルファ値を往復させる速さ)
    public const float GAUGE_PREDICTION_BLINK_SPEED = 2f;
    // 攻撃対象選択中、予測ダメージ分のHPゲージ点滅と連動してカメラを寄せる際の距離倍率
    // (通常距離を100とした場合、85相当になるようにする)
    public const float BATTLE_CAMERA_TARGET_SELECT_ZOOM_SCALE = 0.85f;
    // カメラのズームに合わせてキャラクターを追従するUI(HPゲージ等)を伸縮させる場合の、大きさの倍率の下限・上限
    // (引いた時に読めないほど小さく、寄った時に画面を覆うほど大きくならないようにする)
    public const float FOLLOW_UI_ZOOM_SCALE_MIN = 0.7f;
    public const float FOLLOW_UI_ZOOM_SCALE_MAX = 1.5f;

    // ダッシュスラッシュ: ダッシュ開始時の前方向速度
    public const float DASH_SLASH_INITIAL_SPEED             = 10f;
    // ジャンプスラッシュ: ジャンプ開始時の前方向速度
    public const float JUMP_SLASH_INITIAL_SPEED             = 5.0f;
    // ジャンプスラッシュ: 放物運動の1フレームあたりの最大経過時間。フレームが飛んだ際に軌道の途中まで一気に進むことを防ぐ
    public const float JUMP_SLASH_MAX_DELTA_TIME            = 1f / 30f;
    // ダッシュスラッシュ: ターゲット不在時に前方へ進むゴール距離
    public const float DASH_SLASH_FALLBACK_GOAL_DISTANCE    = 3f;
    // ダッシュスラッシュ: 攻撃判定を発動するターゲットとの距離閾値
    public const float DASH_SLASH_ATTACK_TRIGGER_DISTANCE   = 1.5f;
    // ダッシュスラッシュ: 斬撃フェーズへ移行した際の速度倍率
    public const float DASH_SLASH_SLASHING_SPEED_MULTIPLIER = 1.5f;
    // ダッシュスラッシュ: 着地した際に、駆け出しの効果音(足音・風切り)を消すまでの時間(秒)
    public const float DASH_SLASH_DASH_SE_FADE_TIME         = 0.05f;
    // ダッシュスラッシュ: 攻撃が命中した際に、命中音が埋もれないよう駆け出しの効果音を下げる割合(再生開始時の音量に対する割合)
    public const float DASH_SLASH_DASH_SE_DUCK_RATE         = 0.35f;
    // ダッシュスラッシュ: 攻撃が命中した際に、駆け出しの効果音を下げきるまでの時間(秒)
    public const float DASH_SLASH_DASH_SE_DUCK_TIME         = 0.02f;
    // ダッシュスラッシュ: 直前のタイルとの高低差がこの値以下であれば、そのタイルへ進むことが出来る
    public const float DASH_SLASH_PASSABLE_HEIGHT_DIFF      = 0.25f;
    // ジャンプスラッシュ: 着地タイルとの高低差がこの値以内の相手のみ攻撃対象とする
    public const float JUMP_SLASH_ATTACKABLE_HEIGHT_DIFF    = 0.25f;
    // ジャンプスラッシュ: キャラクターを飛び越える際に、タイルの高さへ加算するキャラクターの高さ(暫定で全キャラクター共通)
    public const float JUMP_SLASH_CHARACTER_HEIGHT          = 1.0f;

    public const string INPUT_CAMERA_STRING = "CAMERA";
    public const string OBJECT_TAG_NAME_CHARA_SKIN_MESH     = "CharacterSkinMesh";
    public const string GUIDE_SPRITE_FOLDER_PASS            = "Sprites/Originals/UI/InputGuide/";
    public const string TILE_MATERIALS_FOLDER_PASS          = "Materials/Tile/";

    // セーブスロット数(オートセーブ1 + ユーザーセーブ3)。オートセーブ枠はインデックス0固定。
    public const int USER_SAVE_SLOT_COUNT      = 4;
    public const int USER_SAVE_AUTO_SLOT_INDEX = 0;

    // ショップの品揃え数(1回の抽選で並ぶ商品の種類数)
    public const int SHOP_LINEUP_SIZE      = 4;
    // ショップの各商品の在庫数の範囲(抽選時にこの範囲内でランダムに決定)
    public const int SHOP_ITEM_STOCK_MIN   = 1;
    public const int SHOP_ITEM_STOCK_MAX   = 3;

    // 戦闘の早送り倍率としてオプションで選択できる値(先頭が既定値)
    static public readonly float[] BATTLE_FAST_FORWARD_RATES = { 2.0f, 3.0f };
    // 早送りをこの秒数(実時間)以上続けた場合、CONFIRMを離すまでの間CONFIRM入力を無効化する。
    // 早送り中に操作が必要な場面へ切り替わった際、押しっぱなしのCONFIRMを離した瞬間に意図しない決定が行われるのを防ぐ。
    // (状態の切り替わりの隙間で短く押しただけの場合は、従来通り離した瞬間の決定入力として扱う)
    public const float BATTLE_FAST_FORWARD_SUPPRESS_CONFIRM_TIME = 0.2f;
#if UNITY_EDITOR
    public const string DEBUG_TRANSION_INPUT_HASH_STRING    = "DEBUG";
    public const string GUIDE_SPRITE_FILE_NAME              = "Preview Keyboard & Mouse";
#elif UNITY_STANDALONE_WIN
    public const string GUIDE_SPRITE_FILE_NAME              = "Preview Steam Deck";
#else
    public const string GUIDE_SPRITE_FILE_NAME              = "Preview Steam Deck";
#endif

    static public readonly float DOT_THRESHOLD = Mathf.Cos(CHARACTER_ANGLE_THRESHOLD_DEGREES * Mathf.Deg2Rad);
}