using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using System.Collections.Generic;
using System.Linq;
using Frontier.StateMachine;
using UnityEngine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// 味方が予約したスキル攻撃(連携予約)を表示するPresenterです。
    /// 予約しているキャラクターにはモデルのふちを染めるリムライトを付加し、
    /// 攻撃対象となっているキャラクターには頭上のHPゲージにマーカーを表示します(複数の予約の対象となっている場合は件数も表示し、連携の人数の上限に達した場合は専用のマーカーに変えます)。
    /// また、予約しているキャラクターから、その攻撃対象の各キャラクターへ、連携のテーマカラーの線(山なりの曲線)を結びます。
    /// 線(SkillReservationLine)は攻撃予告線と同じ山なりの曲線の計算(ArcLineBase)を共有しますが、画面が煩雑にならないよう、また攻撃予告線と区別できるよう、アニメーションは行わず静止させて表示します。
    /// 予約(SkillActionReservationQueue)は戦闘の確定時・連携攻撃の実行時・対象の撃破時等、シーケンス中にも変化するため、
    /// 毎フレームの更新ではなく変化の通知を契機に更新します。
    /// </summary>
    public class SkillReservationPresenter : PhasePresenterBase
    {
        [Inject] private SkillActionReservationQueue _reservationQueue = null;
        [Inject] private MoraleCooperativeLimiter _cooperativeLimiter = null;
        [Inject] private PrefabRegistry _prefabReg = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        // リムライトのマテリアル(Frontier/Character/RimLightOverlay)の、ふちの色のプロパティ名
        private const string RIM_COLOR_PROPERTY = "_RimColor";
        // 連携予約の線のマテリアル(Sprites/Default)の、色のプロパティ名
        private const string LINE_COLOR_PROPERTY = "_Color";

        // ふちの色を連携のテーマカラーに揃えたリムライトのマテリアル(付加・解除の判定に同じものを用いるため、一度だけ生成して使い回す)
        private Material _rimMaterial = null;
        // 色を連携のテーマカラーに揃えた、連携予約の線のマテリアル(全ての線で共有するため、一度だけ生成して使い回す)
        private Material _lineMaterial = null;

        // 生成済みの連携予約の線(本数が増えた場合のみ追加で生成し、以降は使い回す)
        private readonly List<SkillReservationLine> _lines = new List<SkillReservationLine>();
        // HPゲージを表示中のキャラクター(予約データのキーからキャラクターを引くため、更新の度に作り直す)
        private readonly Dictionary<CharacterKey, Character> _displayedCharacters = new Dictionary<CharacterKey, Character>();

        public void Setup()
        {
            _rimMaterial = CooperativeColorConfig.CreateThemedMaterial( _prefabReg.SkillReservationRimMaterial, RIM_COLOR_PROPERTY );
            _reservationQueue.OnChanged += Refresh;
            _cooperativeLimiter.OnLimitChanged += Refresh;
        }

        /// <summary>
        /// 全キャラクターについて、予約しているか・攻撃対象となっているかの表示を更新します
        /// </summary>
        private void Refresh()
        {
            var rimMaterial = _rimMaterial;
            var hpGauges    = _uiSystem.BattleUi.HpGauges;

            _displayedCharacters.Clear();
            foreach( var chara in hpGauges.GetDisplayedCharacters() )
            {
                var key = chara.GetCharacterKey();
                _displayedCharacters[key] = chara;

                if( _reservationQueue.TryPeekByAttackerKey( key, out _ ) ) { chara.AttachOverlayMaterial( rimMaterial ); }
                else { chara.DetachOverlayMaterial( rimMaterial ); }

                hpGauges.SetReservationTargetCount( chara, _reservationQueue.CountReservationsTargeting( key ), _cooperativeLimiter.IsReachedMax( key ) );
            }

            RefreshLines();
        }

        /// <summary>
        /// 予約しているキャラクターから、その攻撃対象の各キャラクターへ線を結びます(攻撃対象が複数の場合は、それぞれへ結びます)
        /// </summary>
        private void RefreshLines()
        {
            int lineCount = 0;

            foreach( var reservation in _reservationQueue.GetAll() )
            {
                if( !_displayedCharacters.TryGetValue( reservation.AttackerKey, out var attacker ) ) { continue; }

                foreach( var targetKey in reservation.AttackTargetCharaKeys.Distinct() )
                {
                    if( !_displayedCharacters.TryGetValue( targetKey, out var target ) ) { continue; }

                    // 線は予約者の頭の上から出す(頭の骨が見つからないモデルは、足元から一定の高さから出す)
                    var line = GetOrCreateLine( lineCount++ );
                    if( attacker.TryGetHeadPosition( out var headPos ) ) { line.ShowFromHead( headPos, target.transform.position ); }
                    else { line.Show( attacker.transform.position, target.transform.position ); }
                }
            }

            for( int i = lineCount; i < _lines.Count; ++i )
            {
                // シーンの破棄等で既に破棄されている場合は対象外とする
                if( null != _lines[i] ) { _lines[i].Hide(); }
            }
        }

        /// <summary>
        /// 指定番目の線を取得します。生成済みの本数が足りない場合は生成し、連携のテーマカラーに揃えたマテリアルを割り当てます
        /// </summary>
        private SkillReservationLine GetOrCreateLine( int index )
        {
            if( _lines.Count <= index )
            {
                var line = _hierarchyBld.CreateComponentAndOrganize<SkillReservationLine>( _prefabReg.SkillReservationLinePrefab, false );
                // 線本体(ルートのLineRenderer)と同じマテリアルを使う部分(矢じり等)をテーマカラーにする。
                // 縁取り等、別のマテリアルを使う部分はプレハブの色のままとする
                var sourceMaterial = line.GetComponent<LineRenderer>().sharedMaterial;
                if( null == _lineMaterial ) { _lineMaterial = CooperativeColorConfig.CreateThemedMaterial( sourceMaterial, LINE_COLOR_PROPERTY ); }
                foreach( var lineRenderer in line.GetComponentsInChildren<LineRenderer>( true ) )
                {
                    if( lineRenderer.sharedMaterial == sourceMaterial ) { lineRenderer.sharedMaterial = _lineMaterial; }
                }

                _lines.Add( line );
            }

            return _lines[index];
        }
    }
}
