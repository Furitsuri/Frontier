using Frontier.Stage;
using Frontier.Battle;
using Frontier.Entities;
using UnityEngine;
using UnityEngine.Serialization;
using Zenject;
using static Constants;

namespace Frontier.UI
{
    public class BattleParameterUI : UiMonoBehaviour
    {
        [Header( "LeftWindowParam" )]
        [FormerlySerializedAs( "_playerParameter" )]
        [SerializeField] private CharacterParameterUI _allyParameter;          // 左側表示のパラメータUIウィンドウ

        [Header( "RightWindowParam" )]
        [SerializeField] private CharacterParameterUI _enemyParameter;         // 右側表示のパラメータUIウィンドウ

        [Header( "Parameter_attackDirection" )]
        [SerializeField] private ParameterAttackDirectionUI _attackDirection;  // パラメータUI間上の攻撃(回復)元から対象への表示

        public CharacterParameterUI AllyParameter => _allyParameter;
        public CharacterParameterUI EnemyParameter => _enemyParameter;
        public ParameterAttackDirectionUI AttackDirection => _attackDirection;

        public override void Setup()
        {
            _allyParameter.Setup();
            _enemyParameter.Setup();
            _attackDirection.Setup();

            _allyParameter.gameObject.SetActive( false );
            _enemyParameter.gameObject.SetActive( false );
        }
    }
}