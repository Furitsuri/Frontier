using Frontier.Combat;
using Frontier.Battle;
using Frontier.UI;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Frontier
{
    public class PlayerCommandUI : UiMonoBehaviour
    {
        [SerializeField] private GameObject _TMPCommandStringSample;
        [SerializeField] private CommandItem _commandItemSample;
        [Header( "選択不可の項目(スキルゲージの不足・スキル未装備等)の文字色(通常/カーソルが合っている場合)" )]
        [SerializeField] private Color _disabledColor           = new Color( 0.5f, 0.5f, 0.5f, 1.0f );
        [SerializeField] private Color _disabledSelectedColor   = new Color( 0.55f, 0.3f, 0.3f, 1.0f );

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private MenuSelectMarkerHandle _selectMarker = null;    // 選択中の項目を示すマーク
        private MenuSelectMarkerHandle SelectMarker => LazyInject.GetOrCreate( ref _selectMarker, () => _hierarchyBld.InstantiateWithDiContainer<MenuSelectMarkerHandle>( false ) );

        private List<CommandItem> _commandItems = new List<CommandItem>();
        private HashSet<int> _disabledItemIndices = new HashSet<int>();  // 選択不可として表示する項目(_commandItemsの添字)
        private RectTransform _commandUIBaseRectTransform;
        private VerticalLayoutGroup _cmdTextVerticalLayout;
        private float _defaultWidth; // Setup()時点の幅。表示するコマンドの文字列がこれより狭い場合はこの幅を下限として使う
        private Vector2 _defaultAnchoredPosition; // Setup()時点の位置。SetHorizontalOffset()はこの位置を基準にずらす
        private ICommandCursorProvider _activeCommandScript;
        private Dictionary<COMMAND_TAG, LocKey> _commandTextKeys;
        private LocKey[] _useSkillOptionTextKeys;
        private LocKey[] _reservedActionOptionTextKeys;
        private LocKey[] _tileMenuOptionTextKeys;

        /// <summary>
        /// コマンドの文字列を初期化します
        /// MEMO : コマンドが新しく増える度に文字列を追加してください
        /// </summary>
        void InitCommandStrings()
        {
            // コマンドメニューに並ぶコマンドの文言。
            // 移動(COMMAND_TAG.MOVE)は、タイル選択での決定から直接行うためメニューには並ばず、文言を持たない
            _commandTextKeys = new Dictionary<COMMAND_TAG, LocKey>
            {
                { COMMAND_TAG.ATTACK, LocKey.UI_CMD_ATTACK },
                { COMMAND_TAG.SKILL,  LocKey.UI_CMD_SKILL },
                { COMMAND_TAG.WAIT,   LocKey.UI_CMD_WAIT },
            };

            _useSkillOptionTextKeys = new LocKey[( int ) USE_SKILL_OPTION_TAG.NUM]
            {
                LocKey.UI_CMD_USE_SKILL_OPTION_EXECUTION,    // EXECUTION
                LocKey.UI_CMD_USE_SKILL_OPTION_QUEUE,        // QUEUE
                LocKey.UI_CMD_USE_SKILL_OPTION_COOPERATIVE,  // COOPERATIVE
            };
            Debug.Assert( _useSkillOptionTextKeys.Length == ( int ) USE_SKILL_OPTION_TAG.NUM );

            _reservedActionOptionTextKeys = new LocKey[( int ) RESERVED_ACTION_OPTION_TAG.NUM]
            {
                LocKey.UI_CMD_RESERVED_ACTION_EXECUTE,  // EXECUTE
            };
            Debug.Assert( _reservedActionOptionTextKeys.Length == ( int ) RESERVED_ACTION_OPTION_TAG.NUM );

            _tileMenuOptionTextKeys = new LocKey[( int ) TILE_MENU_OPTION_TAG.NUM]
            {
                LocKey.UI_CMD_OPTION,    // OPTION
                LocKey.UI_CMD_TURN_END,  // TURN_END
#if UNITY_EDITOR
                LocKey.UI_CMD_QUIT_BATTLE_DEBUG,  // QUIT_BATTLE_DEBUG
#endif // UNITY_EDITOR
            };
            Debug.Assert( _tileMenuOptionTextKeys.Length == ( int ) TILE_MENU_OPTION_TAG.NUM );
        }

        // Update is called once per frame
        void Update()
        {
            UpdateSelectCommand();
        }

        /// <summary>
        /// プレイヤーコマンドの更新処理を行います
        /// </summary>
        void UpdateSelectCommand()
        {
            if( _commandItems.Count == 0 ) { return; }

            int currentIndex = ( _activeCommandScript != null ) ? _activeCommandScript.GetCurrentIndex() : -1;

            // 通常の項目は白色、選択項目は赤色とする。選択不可の項目はそれぞれグレー寄りの色とする
            for( int i = 0; i < _commandItems.Count; ++i )
            {
                bool isSelected = ( i == currentIndex );
                bool isDisabled = _disabledItemIndices.Contains( i );

                if( isDisabled )    { _commandItems[i].SetColor( isSelected ? _disabledSelectedColor : _disabledColor ); }
                else                { _commandItems[i].SetColor( isSelected ? Color.red : Color.white ); }
            }

            // マークは、このメニューが操作対象である間のみ表示する(通知のダイアログ等の背後に残っている間は、文字色のみで選択中の項目を示す)
            bool isOperable = ( _activeCommandScript != null ) && _activeCommandScript.IsAcceptingInput;
            bool isInRange  = ( 0 <= currentIndex && currentIndex < _commandItems.Count );
            SelectMarker.PointTo( ( isOperable && isInRange ) ? _commandItems[currentIndex].Label : null );
        }

        /// <summary>
        /// プレイヤーコマンドの選択UIの下地となるRectTransformの大きさを更新します。
        /// 幅は _commandItems の中で最も長い文字列に合わせて自動調整します(_defaultWidthを下限とする)。
        /// 文字列は中央揃えのため、選択中の項目を示すマークの分の幅は左右両側に確保します。
        /// </summary>
        /// <param name="PLCommands">プレイヤーのコマンド構造体配列</param>
        void ResizeUIBaseRectTransform( float fontSize, int executableCmdNum )
        {
            float marginSize   = _cmdTextVerticalLayout.padding.top * 2f;  // 上下のマージンサイズが存在するため2倍の値
            float intervalSize = _cmdTextVerticalLayout.spacing;
            float horizontalMarginSize = _cmdTextVerticalLayout.padding.left + _cmdTextVerticalLayout.padding.right;

            float maxTextWidth = 0f;
            foreach( var item in _commandItems )
            {
                maxTextWidth = Mathf.Max( maxTextWidth, item.GetPreferredWidth() );
            }
            float markerWidth = SelectMarker.GetRequiredWidth( fontSize ) * 2f;
            float width = Mathf.Max( _defaultWidth, maxTextWidth + markerWidth + horizontalMarginSize );

            _commandUIBaseRectTransform.sizeDelta = new Vector2( width, marginSize + ( fontSize + intervalSize ) * executableCmdNum - intervalSize );
        }

        /// <summary>
        /// 表示位置を、既定の位置から横方向に指定量ずらします。0を指定すると既定の位置に戻ります。
        /// </summary>
        public void SetHorizontalOffset( float offsetX )
        {
            _commandUIBaseRectTransform.anchoredPosition = _defaultAnchoredPosition + new Vector2( offsetX, 0f );
        }

        /// <summary>
        /// カーソル位置を提供するスクリプトを登録します。nullを渡すと登録を解除します。
        /// </summary>
        /// <param name="script">登録するスクリプト</param>
        public void RegistCommandScript( ICommandCursorProvider script )
        {
            _activeCommandScript = script;
        }

        /// <summary>
        /// スキル使用オプションのリストをUIに設定します。
        /// 表示する選択肢を options で、そのうち選択不可として表示する選択肢を disabledOptions で指定します。
        /// </summary>
        public void SetUseSkillOptionList( List<USE_SKILL_OPTION_TAG> options, IReadOnlyCollection<USE_SKILL_OPTION_TAG> disabledOptions = null )
        {
            float fontSize = 0;

            foreach( var command in _commandItems )
            {
                Destroy( command.gameObject );
            }
            _commandItems.Clear();
            _disabledItemIndices.Clear();

            for( int i = 0; i < options.Count; ++i )
            {
                CommandItem commandItem = _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<CommandItem>( _commandItemSample.gameObject, true, false, "option_" + i );
                commandItem.Setup();
                commandItem.transform.SetParent( this.gameObject.transform, false );
                commandItem.SetTextKey( _useSkillOptionTextKeys[( int ) options[i]] );
                _commandItems.Add( commandItem );

                if( disabledOptions != null && disabledOptions.Contains( options[i] ) ) { _disabledItemIndices.Add( i ); }

                fontSize = commandItem.GetFontSize();
            }

            ResizeUIBaseRectTransform( fontSize, options.Count );
        }

        /// <summary>
        /// スキル予約に対する操作の選択肢リストをUIに設定します。
        /// 表示する選択肢を options で指定します。
        /// </summary>
        public void SetReservedActionOptionList( List<RESERVED_ACTION_OPTION_TAG> options )
        {
            float fontSize = 0;

            foreach( var command in _commandItems )
            {
                Destroy( command.gameObject );
            }
            _commandItems.Clear();
            _disabledItemIndices.Clear();

            for( int i = 0; i < options.Count; ++i )
            {
                CommandItem commandItem = _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<CommandItem>( _commandItemSample.gameObject, true, false, "option_" + i );
                commandItem.Setup();
                commandItem.transform.SetParent( this.gameObject.transform, false );
                commandItem.SetTextKey( _reservedActionOptionTextKeys[( int ) options[i]] );
                _commandItems.Add( commandItem );

                fontSize = commandItem.GetFontSize();
            }

            ResizeUIBaseRectTransform( fontSize, options.Count );
        }

        /// <summary>
        /// タイルメニュー(Option/Turn End)の選択肢リストをUIに設定します。
        /// </summary>
        public void SetTileMenuOptionList( List<TILE_MENU_OPTION_TAG> options )
        {
            float fontSize = 0;

            foreach( var command in _commandItems )
            {
                Destroy( command.gameObject );
            }
            _commandItems.Clear();
            _disabledItemIndices.Clear();

            for( int i = 0; i < options.Count; ++i )
            {
                CommandItem commandItem = _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<CommandItem>( _commandItemSample.gameObject, true, false, "option_" + i );
                commandItem.Setup();
                commandItem.transform.SetParent( this.gameObject.transform, false );
                commandItem.SetTextKey( _tileMenuOptionTextKeys[( int ) options[i]] );
                _commandItems.Add( commandItem );

                fontSize = commandItem.GetFontSize();
            }

            ResizeUIBaseRectTransform( fontSize, options.Count );
        }

        /// <summary>
        /// 実行可能なコマンドをコマンドリストUIに設定します
        /// </summary>
        /// <param name="executableCommands">実行可能なコマンドリスト</param>
        /// <param name="textKeyOverrides">既定のコマンド名の代わりに表示する文言の指定(指定のないコマンドは既定のコマンド名で表示します)</param>
        /// <param name="disabledCommands">executableCommandsのうち、選択不可として表示するコマンド</param>
        public void SetExecutableCommandList( in List<COMMAND_TAG> executableCommands, IReadOnlyDictionary<COMMAND_TAG, LocKey> textKeyOverrides = null, IReadOnlyCollection<COMMAND_TAG> disabledCommands = null )
        {
            float fontSize = 0;

            foreach( var command in _commandItems )
            {
                Destroy( command.gameObject );
            }
            _commandItems.Clear();
            _disabledItemIndices.Clear();

            // 実行可能なコマンドの文字列をリストに追加し、そのゲームオブジェクトを子として登録
            for( int i = 0; i < executableCommands.Count; ++i )
            {
                CommandItem commandItem = _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<CommandItem>( _commandItemSample.gameObject, true, false, "command_" + i );
                commandItem.Setup();
                commandItem.transform.SetParent( this.gameObject.transform, false );
                if( !_commandTextKeys.TryGetValue( executableCommands[i], out LocKey textKey ) )
                {
                    Debug.Assert( false, $"コマンドメニューに表示する文言が設定されていないコマンドです : {executableCommands[i]}" );
                    continue;
                }

                if( null != textKeyOverrides && textKeyOverrides.TryGetValue( executableCommands[i], out LocKey overrideKey ) )
                {
                    textKey = overrideKey;
                }
                commandItem.SetTextKey( textKey );
                _commandItems.Add( commandItem );

                if( disabledCommands != null && disabledCommands.Contains( executableCommands[i] ) ) { _disabledItemIndices.Add( _commandItems.Count - 1 ); }

                fontSize = commandItem.GetFontSize();
            }

            // 選択可能なコマンド数を用いてUIの下地の大きさを変更
            ResizeUIBaseRectTransform( fontSize, executableCommands.Count );
        }

        public override void Setup()
        {
            base.Setup();

            Debug.Assert( _hierarchyBld != null, "HierarchyBuilderBaseのインスタンスが生成されていません。Injectの設定を確認してください。" );

            _commandUIBaseRectTransform     = gameObject.GetComponent<RectTransform>();
            _cmdTextVerticalLayout          = gameObject.GetComponent<VerticalLayoutGroup>();
            TextMeshProUGUI[] commandNames  = gameObject.GetComponentsInChildren<TextMeshProUGUI>();
            _defaultWidth                   = _commandUIBaseRectTransform.sizeDelta.x;
            _defaultAnchoredPosition        = _commandUIBaseRectTransform.anchoredPosition;

            // childControlWidthがfalseだと、下地(_commandUIBaseRectTransform)の幅を変更しても
            // 各CommandItemの幅は追従しないため、テキストが折り返されたままになってしまう。
            // trueにすることでchildForceExpandWidthと合わせて下地の幅に子要素の幅が追従するようにする
            _cmdTextVerticalLayout.childControlWidth = true;

            InitCommandStrings();   // コマンド文字列を初期化
        }
    }
}
