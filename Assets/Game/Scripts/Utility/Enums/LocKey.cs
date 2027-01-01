/// <summary>
/// ローカライズ文字列を参照するためのキーです。
/// 実際の文言は Resources/Localization/{言語名}/ 以下のJSONに、内容に応じてファイルを分けて定義されます
/// (UI.json: 画面上の短い文言、Talk.json: 会話文、Skill.json: スキルの説明文)。
/// どのファイルに定義しても読み込まれますが、同じキーを複数のファイルに定義することは出来ません。
/// </summary>
public enum LocKey
{
    None,

    // ステータス
    UI_STATUS_LEVEL,
    UI_STATUS_HP,
    UI_STATUS_MOVE,
    UI_STATUS_JUMP,
    UI_STATUS_SKILL_GAUGE,
    UI_STATUS_ATTACK,
    UI_STATUS_DEFFENCE,

    // コマンド
    UI_CMD_ATTACK,
    UI_CMD_SKILL,
    UI_CMD_WAIT,
    UI_CMD_USE_SKILL_OPTION_EXECUTION,
    UI_CMD_USE_SKILL_OPTION_QUEUE,
    UI_CMD_USE_SKILL_OPTION_COOPERATIVE,
    UI_CMD_RESERVED_ACTION_EXECUTE,
    UI_CMD_OPTION,
    UI_CMD_TURN_END,
    UI_CMD_QUIT_BATTLE_DEBUG,
    UI_CMD_TROOPS,
    UI_CMD_LEVEL_UP,
    UI_CMD_STATUS_UP,
    UI_CMD_SKILL_EQUIP,
    UI_CMD_SKILL_REMOVE,
    UI_CMD_SAVE,
    UI_CMD_LOAD,
    UI_CMD_DELETE,
    UI_CMD_EXIT_GAME,
    UI_CMD_NEW_GAME,
    UI_CMD_LOAD_GAME,

    // 確認ダイアログ
    UI_CONFIRM_YES,
    UI_CONFIRM_NO,
    UI_CONFIRM_EXIT_GAME_MESSAGE,
    UI_CONFIRM_DELETE_SAVE_MESSAGE,

    // スキル説明文
    EXPL_SKILL_DASH_SLASH,
    EXPL_SKILL_JUMP_SLASH,

    // 戦闘UI
    UI_BATTLE_ANIMA,

    // ステージリザルト画面
    UI_STAGE_RESULT_TITLE,
    UI_STAGE_RESULT_TURN,

    // 雇用フェーズ コマンド
    UI_CMD_EMPLOY,
    UI_CMD_DISMISS,

    // 解雇確認ダイアログ
    UI_CONFIRM_DISMISS_MEMBER_MESSAGE,

    // 雇用フェーズ 施設名
    UI_FACILITY_RECRUIT,

    // 雇用/解雇画面突入時の店主の会話
    UI_TALK_SHOPKEEPER_NAME,
    UI_TALK_EMPLOY_AVAILABLE,
    UI_TALK_EMPLOY_NONE_AVAILABLE,
    UI_TALK_DISMISS_AVAILABLE,
    UI_TALK_DISMISS_NONE_AVAILABLE,

    // 解雇完了確認ダイアログ(チェック済みメンバーをまとめて解雇)
    UI_CONFIRM_DISMISS_COMPLETED_MESSAGE,

    // 雇用/解雇完了確認(会話ウィンドウ形式、対象の単数/複数で文言が異なる)
    UI_TALK_EMPLOY_CONFIRM_SINGULAR,
    UI_TALK_EMPLOY_CONFIRM_PLURAL,
    UI_TALK_DISMISS_CONFIRM_SINGULAR,
    UI_TALK_DISMISS_CONFIRM_PLURAL,

    // フィールド画面
    // {0}にステージ番号(1オリジン)が入る書式文字列です
    UI_FIELD_STAGE_TITLE,

    // ショップ画面の退店時の店主の会話(退店確認/退店後の挨拶)
    UI_TALK_SHOP_LEAVE_CONFIRM,
    UI_TALK_SHOP_FAREWELL,

    // ショップ画面 施設名(ヘッダーの画面タイトル)/入店時の店主の挨拶
    UI_FACILITY_SHOP,
    UI_TALK_SHOP_GREETING,

    // ショップ画面の購入時の店主の会話(他の画面から戻った際の声かけ/購入個数の確認)
    UI_TALK_SHOP_ANYTHING_ELSE,
    UI_TALK_SHOP_ASK_QUANTITY,

    // ショップ画面の購入確認(会話ウィンドウ内のYes/No確認)/購入後のお礼
    UI_TALK_SHOP_PURCHASE_CONFIRM,
    UI_TALK_SHOP_THANKS,

    // 戦闘UI 操作状態の案内(グループ移動のメンバー選択中)
    UI_BATTLE_GUIDE_SELECT_GROUP_MEMBERS,

    // 移動先が、暫定移動中の他キャラクターの移動前の位置である場合の確認ダイアログ
    // {0}に、移動前の位置へ戻せなくなるキャラクター名(複数の場合は区切り文字で連結)が入る書式文字列です
    UI_CONFIRM_BLOCK_UNDO_MOVE_MESSAGE,

    // スキル説明文(追加分)
    // MEMO : LocKeyはPrefab等にint値でシリアライズされているため、途中に挿入せず末尾に追加すること
    EXPL_SKILL_HEAL,

    // パッシブスキル説明文
    EXPL_PASSIVE_ATK_UP,
    EXPL_PASSIVE_DEF_UP,

    // 固有スキル説明文
    EXPL_UNIQUE_IRON_WILL,
    EXPL_UNIQUE_KEEN_EYE,
    EXPL_UNIQUE_SOFT_BODY,
    EXPL_UNIQUE_HARD_SHELL,

    // 装備スキル設定画面の警告
    // {0}に、使用出来ない(出来なくなる)アクティブスキル名(複数の場合は区切り文字で連結)が入る書式文字列です
    UI_SKILL_EQUIP_WARNING_BECOME_UNUSABLE,
    UI_SKILL_EQUIP_WARNING_UNUSABLE,

    // 布石スキル説明文
    EXPL_SKILL_HOLD_LINE,
    EXPL_SKILL_TAUNT,
    EXPL_SKILL_TRAP,

    // 魔法スキル説明文
    EXPL_SKILL_FIRE_BALL,

    // 戦闘中の通知
    UI_NOTICE_NO_SKILL_EQUIPPED,

    // スキルの使用で士気が下がり、連携の人数の上限を超えた予約が取り消される場合の確認ダイアログ
    // {0}に、予約が取り消されるキャラクター名(複数の場合は区切り文字で連結)が入る書式文字列です
    UI_CONFIRM_CANCEL_RESERVATION_MESSAGE,

    // 自陣営のHPを吸い取るスキル説明文
    EXPL_SKILL_NUISANCE_SWORD,

    // 攻撃した味方が反撃で倒れて士気が下がり、連携の人数の上限を超えた予約が取り消される場合の確認ダイアログ
    // {0}に、予約が取り消されるキャラクター名(複数の場合は区切り文字で連結)が入る書式文字列です
    UI_CONFIRM_COUNTER_CANCEL_RESERVATION_MESSAGE,

    // 直線状に貫通する攻撃スキル説明文
    EXPL_SKILL_TACHIKAZE,

    // 戦闘中にアニマを拾った際の、使い道の選択ダイアログ({0}に獲得量が入る書式文字列です)
    UI_ANIMA_PICK_UP_MESSAGE,
    UI_ANIMA_PICK_UP_ABSORB,
    UI_ANIMA_PICK_UP_STORE,
}
