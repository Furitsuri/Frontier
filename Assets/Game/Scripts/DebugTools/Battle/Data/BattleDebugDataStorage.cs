using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグ用のデータファイルの保存・読込を行います。
    /// 保存先はこのPCのユーザーデータ領域(Application.persistentDataPath/BattleDebug)で、プロジェクト(git)には含めません。
    /// 最後に読み込んだファイル名もこのPCのみ(EditorPrefs)に記憶します
    /// </summary>
    public static class BattleDebugDataStorage
    {
        private const string FolderName         = "BattleDebug";
        private const string FileExtension      = ".json";
        private const string LastFileNameKey    = "Frontier.BattleDebug.LastFileName";

        // ファイルが1つも無い場合に作成する既定データのファイル名
        public const string DefaultFileName     = "Default";

        private static string FolderPath => Path.Combine( Application.persistentDataPath, FolderName );

        /// <summary>
        /// 最後に読み込んだファイル名。未記憶の場合は空文字
        /// </summary>
        public static string LastFileName
        {
            get => EditorPrefs.GetString( LastFileNameKey, string.Empty );
            private set => EditorPrefs.SetString( LastFileNameKey, value );
        }

        /// <summary>
        /// 保存されているファイル名(拡張子なし)の一覧を、名前順で取得します
        /// </summary>
        public static List<string> GetFileNames()
        {
            if( !Directory.Exists( FolderPath ) ) { return new List<string>(); }

            return Directory.GetFiles( FolderPath, "*" + FileExtension )
                .Select( Path.GetFileNameWithoutExtension )
                .OrderBy( name => name, StringComparer.OrdinalIgnoreCase )
                .ToList();
        }

        /// <summary>
        /// ファイル名として使える文字列か(空でない、ファイル名に使えない文字を含まない)を判定します
        /// </summary>
        public static bool IsValidFileName( string fileName )
        {
            return !string.IsNullOrWhiteSpace( fileName ) && fileName.IndexOfAny( Path.GetInvalidFileNameChars() ) < 0;
        }

        public static bool Exists( string fileName )
        {
            return File.Exists( GetFilePath( fileName ) );
        }

        /// <summary>
        /// ファイルを読み込みます。読み込めた場合は、最後に読み込んだファイルとして記憶します
        /// </summary>
        /// <returns>読み込んだデータ。ファイルが無い・壊れている場合はnull</returns>
        public static BattleDebugData Load( string fileName )
        {
            string path = GetFilePath( fileName );
            if( !File.Exists( path ) ) { return null; }

            try
            {
                var data = JsonUtility.FromJson<BattleDebugData>( SaveDataKeyMigrator.Migrate( File.ReadAllText( path ) ) );
                if( data == null || data.Stage == null )
                {
                    Debug.LogWarning( $"[BattleDebugDataStorage] 戦闘デバッグ用のデータを読み込めませんでした: {path}" );
                    return null;
                }

                data.Normalize();
                LastFileName = fileName;
                return data;
            }
            catch( Exception e )
            {
                Debug.LogError( $"[BattleDebugDataStorage] 戦闘デバッグ用のデータの読込に失敗しました: {path}\n{e.Message}" );
                return null;
            }
        }

        /// <summary>
        /// ファイルへ保存します。保存できた場合は、最後に読み込んだファイルとして記憶します(次回の起動時にこのファイルを読み込むため)
        /// </summary>
        /// <returns>保存の成否</returns>
        public static bool Save( BattleDebugData data, string fileName )
        {
            string path = GetFilePath( fileName );

            try
            {
                Directory.CreateDirectory( FolderPath );
                File.WriteAllText( path, JsonUtility.ToJson( data, true ) );
                LastFileName = fileName;
                return true;
            }
            catch( Exception e )
            {
                Debug.LogError( $"[BattleDebugDataStorage] 戦闘デバッグ用のデータの保存に失敗しました: {path}\n{e.Message}" );
                return false;
            }
        }

        /// <summary>
        /// 戦闘デバッグの起動時に読み込むデータを取得します。
        /// 最後に読み込んだファイル → 保存されているファイルの先頭 の順に読込を試み、ファイルが1つも無い場合は既定データを作成・保存して返します
        /// </summary>
        /// <param name="fileName">読み込んだファイル名</param>
        public static BattleDebugData LoadOnLaunch( out string fileName )
        {
            var candidates = new List<string>();
            if( !string.IsNullOrEmpty( LastFileName ) ) { candidates.Add( LastFileName ); }
            candidates.AddRange( GetFileNames() );

            foreach( var candidate in candidates )
            {
                var data = Load( candidate );
                if( data != null )
                {
                    fileName = candidate;
                    return data;
                }
            }

            // 読み込めるファイルが無い場合は、既定データを作成する。既存の(壊れた)ファイルを上書きしないよう、空いている名前を使う
            fileName = DefaultFileName;
            for( int i = 1; Exists( fileName ); ++i ) { fileName = $"{DefaultFileName}{i}"; }

            var defaultData = BattleDebugDefaultData.Create();
            Save( defaultData, fileName );
            Debug.Log( $"[BattleDebugDataStorage] 戦闘デバッグ用のデータが無いため、既定のデータを作成しました: {GetFilePath( fileName )}" );

            return defaultData;
        }

        private static string GetFilePath( string fileName )
        {
            return Path.Combine( FolderPath, fileName + FileExtension );
        }
    }
}

#endif // UNITY_EDITOR
