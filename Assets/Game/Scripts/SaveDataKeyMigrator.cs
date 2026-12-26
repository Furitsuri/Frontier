/// <summary>
/// 旧名称のキーで保存されたデータ(JSON)を、現行のキー名へ置き換えます。
/// Statusを含むデータを、プロジェクト外(Application.persistentDataPath)から読み込む処理で共有します。
/// </summary>
public static class SaveDataKeyMigrator
{
    // 旧名称のキーと、現行名称のキーの対応表。
    // JsonUtilityはキー名が一致しないフィールドを読み飛ばす(値が0になる)ため、読み込み前にキー名を置き換える。
    private static readonly (string Legacy, string Current)[] LegacyKeyRenames =
    {
        ( "\"maxActionGauge\":",      "\"maxSkillGauge\":" ),
        ( "\"CurActionGauge\":",      "\"CurSkillGauge\":" ),
        ( "\"recoveryActionGauge\":", "\"recoverySkillGauge\":" ),
        ( "\"attackRange\":",         "\"maxAttackRange\":" ),
        ( "\"Players\":",             "\"Allies\":" ),              // 戦闘デバッグ用のデータ(BattleDebugData)の味方の配置
    };

    /// <summary>
    /// 旧名称のキーを現行のキー名へ置き換えたJSONを返します。
    /// 次回の保存時に現行のキー名で書き出されるため、置き換えは読み込みの度に行うだけで足ります。
    /// </summary>
    public static string Migrate( string json )
    {
        foreach( var (legacy, current) in LegacyKeyRenames )
        {
            json = json.Replace( legacy, current );
        }

        return json;
    }
}
