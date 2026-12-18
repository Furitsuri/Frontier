using Frontier.Loaders;
using Frontier.Stage;

namespace Frontier.Battle
{
    /// <summary>
    /// 戦闘の組み立て元です。戦闘に使う地形・キャラクターを、どこから読み込むかを表します。
    /// 通常の戦闘ではステージのデータファイル(StageFileBattleSetupSource)、
    /// 戦闘デバッグ(BattleDebugScene)ではデバッグ用のデータから読み込みます
    /// </summary>
    public interface IBattleSetupSource
    {
        /// <summary>
        /// 地形(タイル・ステージプロップ・背景)を読み込みます
        /// </summary>
        /// <param name="stageFileLoader">ステージの読込を行うローダー</param>
        /// <returns>読込の成否</returns>
        bool LoadStage( StageFileLoader stageFileLoader );

        /// <summary>
        /// プレイヤー以外(敵・第三勢力)のキャラクターを読み込み、戦闘に配置します
        /// </summary>
        /// <param name="btlFileLoader">キャラクターの読込を行うローダー</param>
        void LoadCharacters( BattleFileLoader btlFileLoader );
    }
}
