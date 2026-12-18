using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// BattleDebugSceneの起点です。
    /// 戦闘本体はBattleSceneをそのまま使うため、BattleSceneを加算ロードし、このシーンのDIコンテナを親として与えます。
    /// ロードしたBattleSceneはアクティブシーンにします(GetActiveScene()を参照する処理が、本番の起動と同じ結果になるようにするため)
    /// </summary>
    public class BattleDebugSceneLauncher : MonoBehaviour
    {
        private const string BattleSceneName = "BattleScene";

        [Inject] private ZenjectSceneLoader _sceneLoader = null;

        void Start()
        {
            // sceneLoaded は読み込んだシーンの Awake / OnEnable の後、Start の前に呼ばれる。
            // Start 以降に GetActiveScene() を参照する処理(DebugMenuFacade.Init 等)に間に合わせるため、ここでアクティブにする
            SceneManager.sceneLoaded += OnSceneLoaded;
            _sceneLoader.LoadSceneAsync( BattleSceneName, LoadSceneMode.Additive, null, LoadSceneRelationship.Child );
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded( Scene scene, LoadSceneMode mode )
        {
            if( scene.name != BattleSceneName ) { return; }

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.SetActiveScene( scene );
        }
    }
}

#endif // UNITY_EDITOR
