using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier
{

    static public class AnimDatas
    {
        /// <summary>
        /// アニメーションの各遷移条件タグ
        /// </summary>
        public enum AnimeConditionsTag
        {
            NONE = -1,

            WAIT = 0,
            MOVE,
            SINGLE_ATTACK,
            DOUBLE_ATTACK,
            TRIPLE_ATTACK,
            DASH_AND_JUMP_ATK_INITIAL,
            DASH_AND_JUMP_ATK_LATTER,
            GUARD,
            PARRY,
            GET_HIT,
            DIE,
            TELEGRAPH,      // 次のフェーズで使用する攻撃を予約した(予兆を表示した)ことを示す合図。全ての敵で共通して用いる短いモーション
            CAST,           // 回復等、攻撃以外の効果を範囲に及ぼすスキル(PartOfRangeSABase)の使用時のモーション
            SET_TRAP,       // 罠(TrapSA)をタイルに仕掛ける際のモーション
            MAGIC,          // 魔法スキル(MagicSABase)の使用時のモーション。全ての魔法スキルで共通。魔法の発動タイミングはアニメーションイベント(BattleAnimationEventReceiver.CastMagicOnAnimEvent)で指定する

            NUM,
        }

        /// <summary>
        /// アニメーションの各遷移条件名
        /// </summary>
        static public readonly string[] ANIME_CONDITIONS_NAMES =
        {
            "Wait",
            "Run",
            "SingleAttack",
            "DoubleAttack",
            "TripleAttack",
            "DashAndJumpAtk_Initial",
            "DashAndJumpAtk_Latter",
            "Guard",
            "Parry",
            "GetHit",
            "Die",
            "Telegraph",
            "Cast",
            "SetTrap",
            "Magic"
        };

        /// <summary>
        /// キャラクターのAnimatorに該当のアニメーションが存在しない場合に、代わりに用いるアニメーションのタグ。
        /// NONEの場合は代わりのアニメーションを再生せず、再生後すぐに終了したものとして扱います
        /// (スキル専用のアニメーションを持たないキャラクターがスキルを使用した際に、終了待ちで停止しないようにするため)
        /// </summary>
        static public readonly AnimeConditionsTag[] FALLBACK_TAGS =
        {
            AnimeConditionsTag.NONE,            // WAIT
            AnimeConditionsTag.NONE,            // MOVE
            AnimeConditionsTag.NONE,            // SINGLE_ATTACK
            AnimeConditionsTag.SINGLE_ATTACK,   // DOUBLE_ATTACK
            AnimeConditionsTag.SINGLE_ATTACK,   // TRIPLE_ATTACK
            AnimeConditionsTag.NONE,            // DASH_AND_JUMP_ATK_INITIAL (溜めに相当するアニメーションが無いため再生しない)
            AnimeConditionsTag.SINGLE_ATTACK,   // DASH_AND_JUMP_ATK_LATTER
            AnimeConditionsTag.NONE,            // GUARD
            AnimeConditionsTag.GUARD,           // PARRY
            AnimeConditionsTag.NONE,            // GET_HIT
            AnimeConditionsTag.NONE,            // DIE
            AnimeConditionsTag.NONE,            // TELEGRAPH (合図のモーションを持たないキャラクターは再生しない。予兆の範囲表示のみとなる)
            AnimeConditionsTag.NONE,            // CAST (モーションを持たないキャラクターは再生しない。スキルのエフェクトのみとなる)
            AnimeConditionsTag.CAST,            // SET_TRAP
            AnimeConditionsTag.CAST,            // MAGIC (魔法のモーションを持たないキャラクターは詠唱のモーションで代用する)
        };

        // 攻撃アニメーションのタグ。添字は、その攻撃の後に残っている追加の攻撃回数を表す
        static private readonly AnimeConditionsTag[] ATTACK_TAGS =
        {
            AnimeConditionsTag.SINGLE_ATTACK,
            AnimeConditionsTag.DOUBLE_ATTACK,
            AnimeConditionsTag.TRIPLE_ATTACK,
        };

        // アニメーション名ハッシュリスト
        static public List<int> AnimNameHashList;
        // 攻撃遷移終了判定に用いる名称
        static public string AtkEndStateName;

        /// <summary>
        /// 初期化します
        /// </summary>
        static public void Init()
        {
            // タグとアニメーションの数は一致していること
            Debug.Assert(ANIME_CONDITIONS_NAMES.Length == (int)AnimeConditionsTag.NUM);
            Debug.Assert(FALLBACK_TAGS.Length == (int)AnimeConditionsTag.NUM);

            AtkEndStateName = ANIME_CONDITIONS_NAMES[(int)AnimeConditionsTag.SINGLE_ATTACK];

            // ハッシュリストを初期化
            AnimNameHashList = new List<int>();
            foreach( var elem in ANIME_CONDITIONS_NAMES )
            {
                AnimNameHashList.Add( Animator.StringToHash(elem) );
            }
        }

        /// <summary>
        /// 残りの攻撃回数に応じた攻撃アニメーションのタグを取得します。
        /// 複数回攻撃では、最後の攻撃が必ずSINGLE_ATTACKとなります(例 : 2回攻撃であればDOUBLE_ATTACK→SINGLE_ATTACK)
        /// </summary>
        /// <param name="remainingAddAtkNum">その攻撃の後に残っている追加の攻撃回数(1回のみの攻撃、または最後の攻撃であれば0)</param>
        /// <returns>攻撃アニメーションのタグ</returns>
        static public AnimeConditionsTag GetAttackTag( int remainingAddAtkNum )
        {
            return ATTACK_TAGS[Mathf.Clamp( remainingAddAtkNum, 0, ATTACK_TAGS.Length - 1 )];
        }
    }
}