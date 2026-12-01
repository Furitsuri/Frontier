using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using Frontier.UI;
using System.Collections.Generic;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲内の対象全員に攻撃を行うスキルの処理です。
    /// 攻撃回数加算値(AddAtkNum)が設定されている場合は、その回数分だけ攻撃を続けます。
    /// 攻撃アニメーション(AnimDatas.GetAttackTag)は、1つにつき1回分の攻撃を表します
    /// </summary>
    public class PartOfRangeSABase : SkillActionBase
    {
        private enum PartOfRangeSAState
        {
            START,
            WAIT_ATTACK,
            APPLY_DAMAGE,
            END
        }

        private const float ATTACK_ANIM_BLEND_TIME = 0.1f;  // 攻撃アニメーションの開始・終了時のブレンド時間(秒)

        private BattleCharacterCoordinator _btlCharaCdr = null;
        private StageController _stageCtrl              = null;

        private PartOfRangeSAState _state;
        private int _remainingAddAtkNum = 0;    // 再生中の攻撃の後に残っている追加の攻撃回数
        private List<Character> _targetCharacters = null;

        [Inject]
        public PartOfRangeSABase( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, btlRtnCtrl.BtlPresenter, btlRtnCtrl.GetBtlCameraCtrl, btlRtnCtrl.GetBtlFileLoader )
        {
            _targetCharacters   = new List<Character>();
            _btlCharaCdr        = btlRtnCtrl.BtlCharaCdr;
            _stageCtrl          = stageCtrl;

            foreach( var key in targetCharaKeys )
            {
                var targetCharacter = _btlCharaCdr.GetCharacter( key );
                if( null != targetCharacter )
                {
                    _targetCharacters.Add( targetCharacter );
                }
            }
        }

        protected override void StartAction()
        {
            base.StartAction();

            foreach( var target in _targetCharacters )
            {
                _btlCharaCdr.ApplyDamageExpect( _owner, target );
            }

            _remainingAddAtkNum = _owner.BattleParams.SkillModifiedParam.AddAtkNum;
            _state              = PartOfRangeSAState.START;
        }

        protected override void UpdateAction()
        {
            base.UpdateAction();

            switch( _state )
            {
                case PartOfRangeSAState.START:
                    _owner.AnimCtrl.PlayFromStart( AnimDatas.GetAttackTag( _remainingAddAtkNum ), ATTACK_ANIM_BLEND_TIME );
                    _state = PartOfRangeSAState.WAIT_ATTACK;
                    break;
                case PartOfRangeSAState.WAIT_ATTACK:
                    if( !_owner.AnimCtrl.IsInTransition() && _owner.AnimCtrl.IsEndAnimationOnConditionTag( AnimDatas.GetAttackTag( _remainingAddAtkNum ) ) )
                    {
                        _state = PartOfRangeSAState.APPLY_DAMAGE;
                    }
                    break;
                case PartOfRangeSAState.APPLY_DAMAGE:
                    // MEMO : 倒れた対象の実体は、シーケンスが完全に終了するまで破棄されない(BattleCharacterCoordinator.DisposePendingDeadCharacters参照)
                    foreach( var target in _targetCharacters )
                    {
                        if( !target.GetStatusRef.IsDead() ) { ApplyDamageToTarget( target ); }
                    }

                    // 対象が全員倒れた場合は、攻撃回数が残っていても終了する
                    if( 0 < _remainingAddAtkNum && _targetCharacters.Exists( target => !target.GetStatusRef.IsDead() ) )
                    {
                        --_remainingAddAtkNum;
                        _state = PartOfRangeSAState.START;
                    }
                    else
                    {
                        _owner.AnimCtrl.PlayFromStart( AnimDatas.AnimeConditionsTag.WAIT, ATTACK_ANIM_BLEND_TIME );
                        _state = PartOfRangeSAState.END;
                    }
                    break;
                case PartOfRangeSAState.END:
                    break;
            }
        }

        protected override void EndAction()
        {
            base.EndAction();

            _stageCtrl.UnbindGridCursor();
            _stageCtrl.ApplyGridCursor2CharacterTile( _owner );
            _stageCtrl.SetActiveGridCursor( true );
            _stageCtrl.SetActiveTargetCursor( false );
        }

        protected override bool IsFinished()
        {
            return _state == PartOfRangeSAState.END;
        }
    }
}