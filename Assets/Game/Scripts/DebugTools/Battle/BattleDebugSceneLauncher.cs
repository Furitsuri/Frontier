using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// BattleDebugSceneの起点です。
    /// 戦闘本体はBattleSceneをそのまま使うため、BattleSceneを加算ロードし、このシーンのDIコンテナを親として与えます。
    /// ロードしたBattleSceneはアクティブシーンにします(GetActiveScene()を参照する処理が、本番の起動と同じ結果になるようにするため)。
    /// 戦闘を終えた際等は、BattleSceneを読み込み直して最初のメニューへ戻します。
    /// 読み込み直す間は、このシーンに置いた予備のカメラ(背景のみを描画する)が画面を映します
    /// </summary>
    public class BattleDebugSceneLauncher : MonoBehaviour
    {
        private const string BattleSceneName = "BattleScene";

        [Inject] private ZenjectSceneLoader _sceneLoader = null;

        private bool _isReloading           = false;
        private Material _reloadingSkybox   = null;     // 読み込み直す間に表示する背景

        /// <summary>
        /// 読み込んだBattleSceneで、最初のメニューを挟まずに戦闘を開始するか
        /// </summary>
        public bool StartsBattleOnLoaded { get; private set; } = false;

        void Start()
        {
            LoadBattleScene();
        }

        /// <summary>
        /// BattleSceneを破棄して読み込み直します
        /// </summary>
        /// <param name="startsBattle">読み込み直した後、最初のメニューを挟まずに戦闘を開始するか</param>
        public void ReloadBattleScene( bool startsBattle )
        {
            if( _isReloading ) { return; }

            _isReloading            = true;
            StartsBattleOnLoaded    = startsBattle;

            // 背景のマテリアルはシーンごとの設定のため、破棄した後も同じ背景を映せるよう複製しておく
            if( _reloadingSkybox != null ) { Destroy( _reloadingSkybox ); }
            _reloadingSkybox = ( RenderSettings.skybox != null ) ? new Material( RenderSettings.skybox ) : null;

            SceneManager.UnloadSceneAsync( BattleSceneName ).completed += _ =>
            {
                _isReloading            = false;
                RenderSettings.skybox   = _reloadingSkybox;     // この時点では、このシーンがアクティブになっている
                LoadBattleScene();
            };
        }

        private void LoadBattleScene()
        {
            // sceneLoaded は読み込んだシーンの Awake / OnEnable の後、Start の前に呼ばれる。
            // Start 以降に GetActiveScene() を参照する処理(DebugMenuFacade.Init 等)に間に合わせるため、ここでアクティブにする
            SceneManager.sceneLoaded += OnSceneLoaded;
            _sceneLoader.LoadSceneAsync( BattleSceneName, LoadSceneMode.Additive, null, LoadSceneRelationship.Child );
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if( _reloadingSkybox != null ) { Destroy( _reloadingSkybox ); }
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
