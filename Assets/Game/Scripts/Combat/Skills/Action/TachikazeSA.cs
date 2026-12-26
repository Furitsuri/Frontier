using Frontier.Battle;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Sound;
using Frontier.Stage;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 太刀風の実行処理です。
    /// 使用者はその場で通常攻撃のモーションを再生し、攻撃のタイミングで、向いている方向へ風圧(PrefabRegistry.TachikazePrefab)を放ちます。
    /// 風圧は射程の端まで相手を貫通しながら飛び、通過した対象から順にダメージを与えます
    /// (貫通する度にダメージが下がる計算は、BattleCharacterCoordinator.ForecastAttackを参照)。
    /// 風圧のプレハブが未設定の場合は、放った時点で対象全員にダメージを与えます
    /// </summary>
    public class TachikazeSA : StationarySABase
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private PrefabRegistry _prefabReg          = null;
        [Inject] private SoundEffectPlayer _sePlayer        = null;

        private readonly List<Character> _remainingTargets = new List<Character>();    // まだ風圧が通過していない対象
        private Vector3 _direction;                 // 風圧が飛ぶ方向(水平)
        private int _endTileIndex;                  // 風圧が消えるタイル(射程の端)
        private LinearBullet _wind = null;         // 放った風圧(終了時に破棄する)
        private bool _isLaunched    = false;        // 風圧を放ったか
        private bool _isArrived     = false;        // 風圧が射程の端に達したか

        public override int HitNumPerTarget => 1;

        protected override AnimDatas.AnimeConditionsTag UseMotionTag => AnimDatas.AnimeConditionsTag.SINGLE_ATTACK;

        [Inject]
        public TachikazeSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            _skillID = ActiveSkillID.TACHIKAZE;
        }

        protected override void BeginEffect()
        {
            _isLaunched = false;
            _isArrived  = false;

            _remainingTargets.Clear();
            _remainingTargets.AddRange( _targetCharacters );
            SetupDamage( _btlCharaCdr, _targetCharacters );

            DecideCourse();
            CharacterFacing.FaceTile( _owner, _endTileIndex, _stageCtrl );

            _owner.BtlAnimReceiver.IsAttackTimingReached = false;
        }

        protected override void UpdateEffect()
        {
            if( !_isLaunched && _owner.BtlAnimReceiver.IsAttackTimingReached ) { Launch(); }

            if( _isLaunched && !_isArrived ) { HitPassedTargets(); }
        }

        protected override void OnMotionEnded()
        {
            // 攻撃のタイミングのイベントを持たないモーションの場合は、終了時に放つ
            if( !_isLaunched ) { Launch(); }
        }

        protected override bool IsEffectFinished() => _isArrived;

        protected override void EndAction()
        {
            base.EndAction();

            if( _wind != null ) { _wind.Dispose(); }
            _wind = null;
        }

        /// <summary>
        /// 風圧が飛ぶ方向と、消えるタイルを決めます。
        /// 予約してから実行するまでの間に使用者の向きが変わっている場合があるため、対象がいればその方向を用います
        /// </summary>
        private void DecideCourse()
        {
            int ownerTileIndex = _owner.BattleParams.TmpParam.CurrentTileIndex;

            _direction = _owner.GetOrderedForward();
            if( 0 < _targetCharacters.Count )
            {
                int targetTileIndex = _targetCharacters[0].BattleParams.TmpParam.CurrentTileIndex;
                _direction = _stageCtrl.GetTileStaticData( targetTileIndex ).CharaStandPos - _stageCtrl.GetTileStaticData( ownerTileIndex ).CharaStandPos;
            }
            _direction.y = 0f;
            _direction   = _direction.normalized;

            // 対象選択時と同じ計算で範囲を求め、その最も遠いタイルまで飛ばす
            var actionRangeCtrl = _owner.BattleLogic.ActionRangeCtrl;
            var rules           = SkillRangeRules.Get( _skillID, _stageCtrl, _owner );
            var tileData        = new ActionableTileData();
            actionRangeCtrl.ExtractAttackableRangeDataForSkill( ownerTileIndex, _skillID, rules, ref tileData );
            int range           = actionRangeCtrl.ResolveSkillMaxRange( ownerTileIndex, _skillID, rules );
            DirectionalTargetingRange.ExtractTargetableTiles( ownerTileIndex, _direction, range, false, rules, _stageCtrl, _owner.GetCharacterKey(), tileData );

            _endTileIndex = tileData.TargetableTileMap.Keys
                .OrderByDescending( index => _stageCtrl.CalculateTotalRange( ownerTileIndex, index ) )
                .DefaultIfEmpty( ownerTileIndex )
                .First();
        }

        /// <summary>
        /// 風圧を放ちます
        /// </summary>
        private void Launch()
        {
            _isLaunched = true;
            _sePlayer.Play( _prefabReg?.TachikazeSe );

            var prefab = _prefabReg?.TachikazePrefab;
            if( prefab == null )
            {
                Arrive();
                return;
            }

            var windObj = _hierarchyBld.CreateGameObject( prefab, true, prefab.name );
            _wind = windObj.GetComponent<LinearBullet>();
            if( _wind == null )
            {
                Debug.LogWarning( $"{prefab.name} に LinearBullet が付いていないため、放たずにダメージを与えます。" );
                Object.Destroy( windObj );
                Arrive();
                return;
            }

            int ownerTileIndex = _owner.BattleParams.TmpParam.CurrentTileIndex;
            var height         = Vector3.up * _owner.CameraParam.UICameraLookAtCorrectY;
            _wind.SetFiringPoint( _owner.transform.position + height );
            _wind.SetTargetCoordinate( _stageCtrl.GetTileStaticData( _endTileIndex ).CharaStandPos + height );
            _wind.SetFlightTimeFromGridLength( _stageCtrl.CalcurateGridLength( ownerTileIndex, _endTileIndex ) );
            _wind.StartUpdateCoroutine( Arrive );
        }

        /// <summary>
        /// 風圧が射程の端に達した時の処理です。まだダメージを与えていない対象(端のタイルにいる対象等)が残らないようにします
        /// </summary>
        private void Arrive()
        {
            _isArrived = true;

            foreach( var target in _remainingTargets ) { ApplyDamageToTarget( target ); }
            _remainingTargets.Clear();
        }

        /// <summary>
        /// 風圧が通過した対象にダメージを与えます
        /// </summary>
        private void HitPassedTargets()
        {
            for( int i = _remainingTargets.Count - 1; 0 <= i; --i )
            {
                var target = _remainingTargets[i];
                if( !Methods.IsPassedPosition( _wind.transform.position, target.GetPosition(), _direction ) ) { continue; }

                _remainingTargets.RemoveAt( i );
                ApplyDamageToTarget( target );
            }
        }
    }
}
