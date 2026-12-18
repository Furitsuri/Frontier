using Frontier.Loaders;
using Frontier.Stage;

namespace Frontier.Battle
{
    /// <summary>
    /// ステージ名に対応するデータファイル(地形・ステージプロップ・キャラクター)から戦闘を組み立てます。
    /// 通常の戦闘で使用します
    /// </summary>
    public class StageFileBattleSetupSource : IBattleSetupSource
    {
        private readonly string _stageName;

        /// <param name="stageName">ステージ名(FilePathRegistry.StageNamesの要素)</param>
        public StageFileBattleSetupSource( string stageName )
        {
            _stageName = stageName;
        }

        // プレイヤーは配置フェーズでユーザーが配置する
        public bool PlacesPlayers => false;

        public bool LoadStage( StageFileLoader stageFileLoader )
        {
            return stageFileLoader.Load( _stageName );
        }

        public void LoadCharacters( BattleFileLoader btlFileLoader )
        {
            btlFileLoader.CharacterLoad( _stageName );
        }
    }
}
