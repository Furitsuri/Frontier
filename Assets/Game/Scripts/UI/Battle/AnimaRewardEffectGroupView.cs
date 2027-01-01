using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 拾ったアニマを保存した際の獲得エフェクト(AnimaRewardEffectUI)を生成・管理します。
    /// 前の再生が終わる前に次を再生する場合に備え、キャラクター単位ではなく、再生していないものを使い回すプールとして管理します。
    /// 子に配置したテンプレートは、プールの1つ目のインスタンスとしてそのまま使用します。
    /// BattleUIのEffectLayer(パラメータ・コマンド等のHUDより手前)に配置してください。
    /// </summary>
    public class AnimaRewardEffectGroupView : MonoBehaviour
    {
        [Header( "テンプレート" )]
        [Tooltip( "アニマ獲得エフェクトの複製元(兼1つ目のインスタンス)。自身の子として配置します" )]
        [SerializeField] private AnimaRewardEffectUI _template;

        private CharacterFollowUiPlacer _placer;

        // 生成済みのインスタンス一覧(非アクティブなものを使い回す)
        private readonly List<AnimaRewardEffectUI> _effects = new List<AnimaRewardEffectUI>();

        /// <summary>
        /// 初期化します
        /// </summary>
        /// <param name="placer">戦闘UI上での位置・大きさを求めるクラス</param>
        public void Setup( CharacterFollowUiPlacer placer )
        {
            _placer = placer;

            _template.Setup();
            _template.Init( _placer );
            _effects.Clear();
            _effects.Add( _template );
        }

        /// <summary>
        /// 開始位置から指定の位置へ向けてアニマ獲得エフェクトを再生します。
        /// 演出が目標位置へ到達した時点でonArrivedが呼ばれます(実際のアニマ加算は呼び出し側の責務)。
        /// </summary>
        /// <param name="worldPosition">演出の開始位置(ワールド座標)</param>
        /// <param name="targetLocalPos">演出の到達位置(BattleUI上のローカル座標)</param>
        /// <param name="onArrived">到達時に呼ばれる処理</param>
        public void Play( Vector3 worldPosition, Vector2 targetLocalPos, Action onArrived )
        {
            GetOrCreate().Play( worldPosition, targetLocalPos, onArrived );
        }

        /// <summary>
        /// いずれかのアニマ獲得エフェクトが再生中(球が目標位置へ向けて移動中)かどうかを取得します。
        /// ステージクリア演出は、全ての球がUIへ到達するまで開始を待つために使用します。
        /// </summary>
        public bool IsAnyPlaying()
        {
            foreach( var effect in _effects )
            {
                if( effect.IsPlaying ) { return true; }
            }
            return false;
        }

        /// <summary>
        /// 非アクティブなインスタンスを1つ返します。無ければテンプレートを複製して新規生成します。
        /// </summary>
        private AnimaRewardEffectUI GetOrCreate()
        {
            foreach( var effect in _effects )
            {
                if( !effect.gameObject.activeSelf ) { return effect; }
            }

            var newEffect = Instantiate( _template, transform );
            newEffect.Setup();
            newEffect.Init( _placer );
            _effects.Add( newEffect );
            return newEffect;
        }
    }
}
