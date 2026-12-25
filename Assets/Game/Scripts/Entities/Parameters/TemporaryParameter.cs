using Frontier.Combat;
using static Constants;

namespace Frontier.Entities
{
    /// <summary>
    /// 戦闘中のみ一時的に使用するパラメータです
    /// </summary>
    public struct TemporaryParameter
    {
        // 該当コマンドの終了フラグ
        public bool[] IsEndCommand;
        // スキルをキューに積んだ状態か（選択コマンドではなく内部状態フラグ）
        public bool IsSkillQueued;
        // 該当スキルの切替フラグ
        public bool[] IsSkillsToggledON;
        // 該当スキルの使用フラグ
        public bool[] IsSkillsUsed;
        // 該当スキルの使用可否フラグ
        public bool[] IsUseableSkill;
        // 現在位置を示すタイルインデックス
        public int CurrentTileIndex;
        // スキルゲージ消費値
        public int SkillGaugeConsumption;
        // 1回の攻撃におけるHPの予測変動量(複数回攻撃におけるダメージ総量を考慮しない)
        public int ExpectedHpChange;
        // 全ての攻撃におけるHPの予測総変動量(複数回攻撃におけるダメージ総量を考慮する)
        public int TotalExpectedHpChange;
        // 連携攻撃において、このキャラクターに予定されている残りヒット数(0なら通常攻撃、または連携攻撃対象外)
        public int RemainingCooperativeHits;
        // 連携攻撃において、このキャラクターが受けた命中の数と、それによるHPの変動量の合計(連携攻撃の終了時の合計ダメージの表示に使用)
        public int CooperativeHitsReceived;
        public int CooperativeHpChangeTotal;
        // 連携攻撃において、このキャラクターを攻撃対象として登録した全キャラクターの平均レベル
        public float CooperativeAttackerLevel;

        public void Setup()
        {
            IsEndCommand        = new bool[( int ) COMMAND_TAG.NUM];
            IsSkillsToggledON   = new bool[EQUIPABLE_ACTIVE_SKILL_MAX_NUM];
            IsSkillsUsed        = new bool[EQUIPABLE_ACTIVE_SKILL_MAX_NUM];
            IsUseableSkill      = new bool[EQUIPABLE_ACTIVE_SKILL_MAX_NUM];
        }

        /// <summary>
        /// 初期化します
        /// </summary>
        public void Init()
        {
            for( int i = 0; i < ( int ) COMMAND_TAG.NUM; ++i )
            {
                IsEndCommand[i] = false;
            }

            for( int i = 0; i < EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                IsSkillsToggledON[i]    = false;
                IsSkillsUsed[i]         = false;
                IsUseableSkill[i]       = false;
            }

            IsSkillQueued = false;
            TotalExpectedHpChange = ExpectedHpChange = SkillGaugeConsumption = 0;
            RemainingCooperativeHits = 0;
            CooperativeAttackerLevel = 0f;
            CooperativeHitsReceived = CooperativeHpChangeTotal = 0;
        }

        /// <summary>
        /// 現在の値をクローンして返します
        /// 巻き戻しの際にバックアップを取りますが、C#の仕様上、配列部分が参照で渡されてしまうため、
        /// Array.Copyで値渡しになるように書き換えています
        /// </summary>
        /// <returns>クローンした変数</returns>
        public TemporaryParameter Clone()
        {
            TemporaryParameter copy = this;

            copy.IsEndCommand       = ( bool[] ) IsEndCommand.Clone();
            copy.IsSkillsToggledON  = ( bool[] ) IsSkillsToggledON.Clone();
            copy.IsSkillsUsed       = ( bool[] ) IsSkillsUsed.Clone();
            copy.IsUseableSkill     = ( bool[] ) IsUseableSkill.Clone();

            return copy;
        }

        /// <summary>
        /// 全てのパラメータをリセットします
        /// </summary>
        public void Reset()
        {
            Init();
        }

        public void ResetSkillsToggledOn()
        {
            for( int i = 0; i < Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                IsSkillsToggledON[i] = false;
            }
        }

        public void ResetSkillsUsed()
        {
            for( int i = 0; i < Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                IsSkillsUsed[i] = false;
            }
        }

        /// <summary>
        /// ダメージを受けた際のHPの予測変動量を取得します
        /// </summary>
        /// <param name="single">単発攻撃の予測変動量</param>
        /// <param name="total">複数回攻撃の予測総変動量</param>
        public void AssignExpectedHpChange( out int single, out int total )
        {
            single  = ExpectedHpChange;
            total   = TotalExpectedHpChange;
        }

        /// <summary>
        /// 戦闘などにおけるHPの予測変動量を設定します
        /// </summary>
        /// <param name="single">単発攻撃における予測変動量</param>
        /// <param name="total">複数回攻撃における予測総変動量</param>
        public void SetExpectedHpChange( int single, int total )
        {
            ExpectedHpChange        = single;
            TotalExpectedHpChange   = total;
        }

        /// <summary>
        /// 各終了コマンドの状態を設定します
        /// </summary>
        /// <param name="isEnd">設定する終了状態のOnまたはOff</param>
        /// <param name="cmdTag">設定対象のコマンドタグ</param>
        public void SetEndCommandStatus( COMMAND_TAG cmdTag, bool isEnd )
        {
            IsEndCommand[( int ) cmdTag] = isEnd;
        }

        /// <summary>
        /// 連携攻撃における残りヒット数を設定します
        /// </summary>
        public void SetRemainingCooperativeHits( int count )
        {
            RemainingCooperativeHits = count;
        }

        /// <summary>
        /// 連携攻撃において、このキャラクターを攻撃対象として登録した全キャラクターの平均レベルを設定します
        /// </summary>
        public void SetCooperativeAttackerLevel( float averageLevel )
        {
            CooperativeAttackerLevel = averageLevel;
        }

        /// <summary>
        /// 連携攻撃の残りヒット数と、受けた命中の数・HPの変動量の合計、攻撃した側の平均レベルを0に戻します
        /// </summary>
        public void ClearCooperativeHits()
        {
            RemainingCooperativeHits = CooperativeHitsReceived = CooperativeHpChangeTotal = 0;
            CooperativeAttackerLevel = 0f;
        }

        /// <summary>
        /// 攻撃を1回受けた際に呼び出します。連携攻撃の命中であれば、残りヒット数を1消費し、受けた命中の数とHPの変動量を合計へ加えます
        /// </summary>
        /// <param name="hpChange">この命中によるHPの変動量</param>
        /// <returns>連携攻撃の命中であったか(残りヒット数が残っていたか)</returns>
        public bool RecordCooperativeHit( int hpChange )
        {
            if( RemainingCooperativeHits <= 0 ) { return false; }

            --RemainingCooperativeHits;
            ++CooperativeHitsReceived;
            CooperativeHpChangeTotal += hpChange;
            return true;
        }

        public void SetUseableSkillFlag( int index, bool isUseable )
        {
            IsUseableSkill[( int ) index] = isUseable;
        }

        /// <summary>
        /// 行動を終了させます
        /// </summary>
        public void EndAction()
        {
            for( int i = 0; i < ( int ) COMMAND_TAG.NUM; ++i )
            {
                SetEndCommandStatus( ( COMMAND_TAG ) i, true );
            }
        }

        /// <summary>
        /// 現在のターンにおける行動が終了しているかを取得します
        /// MEMO : 仕様上、待機コマンドが終了していれば、行動全てを終了していると判定しています
        /// </summary>
        /// <returns>行動が終了しているか</returns>
        public bool IsEndAction()
        {
            return IsEndCommand[ ( int ) COMMAND_TAG.WAIT ];
        }
    }
}