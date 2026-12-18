using Frontier.DebugTools.StageEditor;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using UnityEngine;
using static Frontier.Loaders.BattleFileLoader;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグ用のデータです。戦闘デバッグ(BattleDebugScene)で組み立てる戦闘の、地形と味方・敵の配置を1つにまとめて持ちます。
    /// 通常のステージデータ(StageData・StageProp・敵の配置データ)と同じ型を使い、読込処理を本番と共有します
    /// </summary>
    [Serializable]
    public class BattleDebugData
    {
        public StageData Stage                                              = null;     // 地形・背景色(タイルは保存用データとして持つ)
        public List<StagePropDataSerializer.StagePropStatusData> StageProps = new List<StagePropDataSerializer.StagePropStatusData>();
        public List<CharacterDeployData> Players                           = new List<CharacterDeployData>();
        public List<CharacterDeployData> Enemies                           = new List<CharacterDeployData>();

        /// <summary>
        /// 複製を作成します。
        /// Status は構造体ですが装備スキルの配列は参照で共有されるため、戦闘で書き換えられても元のデータが変わらないよう、シリアライズを経由して複製します
        /// </summary>
        public BattleDebugData Clone()
        {
            return JsonUtility.FromJson<BattleDebugData>( JsonUtility.ToJson( this ) );
        }

        /// <summary>
        /// 読込後のデータを補完します。
        /// 装備スキル枠の数が定数と異なるデータ(枠の追加前に保存されたもの等)でも扱えるよう、枠数を揃えます
        /// </summary>
        public void Normalize()
        {
            StageProps ??= new List<StagePropDataSerializer.StagePropStatusData>();
            Players    ??= new List<CharacterDeployData>();
            Enemies    ??= new List<CharacterDeployData>();

            NormalizeCharacters( Players );
            NormalizeCharacters( Enemies );
        }

        private static void NormalizeCharacters( List<CharacterDeployData> deployDatas )
        {
            for( int i = 0; i < deployDatas.Count; ++i )
            {
                var deployData = deployDatas[i];
                deployData.status.EnsureSkillSlots();
                deployDatas[i] = deployData;
            }
        }
    }
}

#endif // UNITY_EDITOR
