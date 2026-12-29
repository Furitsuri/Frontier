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
            CAST,           // 魔法スキル(回復・火球等。攻撃・回復を問わず共通)や挑発の使用時のモーション。魔法の発動タイミングはアニメーションイベント(BattleAnimationEventReceiver.CastMagicOnAnimEvent)で指定する
            SET_TRAP,       // 罠(TrapSA)をタイルに仕掛ける際のモーション
            MELEE_SINGLE_ATTACK,    // 弾を持つキャラクターが、近くの相手へ弾を撃たずに近接攻撃を行う際のモーション(Status.MeleeAttackMaxRange)。以下の2つは複数回攻撃用
            MELEE_DOUBLE_ATTACK,
            MELEE_TRIPLE_ATTACK,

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
            "MeleeSingleAttack",
            "MeleeDoubleAttack",
            "MeleeTripleAttack"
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
            AnimeConditionsTag.SINGLE_ATTACK,   // MELEE_SINGLE_ATTACK
            AnimeConditionsTag.DOUBLE_ATTACK,   // MELEE_DOUBLE_ATTACK
            AnimeConditionsTag.TRIPLE_ATTACK,   // MELEE_TRIPLE_ATTACK
        };

        // 攻撃アニメーションのタグ。添字は、その攻撃の後に残っている追加の攻撃回数を表す
        static private readonly AnimeConditionsTag[] ATTACK_TAGS =
        {
            AnimeConditionsTag.SINGLE_ATTACK,
            AnimeConditionsTag.DOUBLE_ATTACK,
            AnimeConditionsTag.TRIPLE_ATTACK,
        };

        // 弾を持つキャラクターが近接攻撃を行う際の攻撃アニメーションのタグ。添字の意味はATTACK_TAGSと同じ
        static private readonly AnimeConditionsTag[] MELEE_ATTACK_TAGS =
        {
            AnimeConditionsTag.MELEE_SINGLE_ATTACK,
            AnimeConditionsTag.MELEE_DOUBLE_ATTACK,
            AnimeConditionsTag.MELEE_TRIPLE_ATTACK,
        };

        // アニメーション名ハッシュリスト
        static public List<int> AnimNameHashList;

        /// <summary>
        /// 初期化します
        /// </summary>
        static public void Init()
        {
            // タグとアニメーションの数は一致していること
            Debug.Assert(ANIME_CONDITIONS_NAMES.Length == (int)AnimeConditionsTag.NUM);
            Debug.Assert(FALLBACK_TAGS.Length == (int)AnimeConditionsTag.NUM);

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
        /// <param name="usesMelee">弾を持つキャラクターが近接攻撃を行う際の、専用のアニメーションを用いるか</param>
        /// <returns>攻撃アニメーションのタグ</returns>
        static public AnimeConditionsTag GetAttackTag( int remainingAddAtkNum, bool usesMelee )
        {
            var tags = usesMelee ? MELEE_ATTACK_TAGS : ATTACK_TAGS;
            return tags[Mathf.Clamp( remainingAddAtkNum, 0, tags.Length - 1 )];
        }
    }
}