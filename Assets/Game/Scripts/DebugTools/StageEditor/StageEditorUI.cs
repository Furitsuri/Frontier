#if UNITY_EDITOR

using Frontier.Stage;
using System;
using System.IO;
using TMPro;
using UnityEngine;
using static Frontier.DebugTools.StageEditor.StageEditorController;

namespace Frontier.DebugTools.StageEditor
{
    public class StageEditorUI : UiMonoBehaviour
    {
        [SerializeField] private GameObject _editParamImage;
        [SerializeField] private GameObject[] _editParams;                  // エディット用のパラメータ群
        [SerializeField] private ConfirmUI _confirmSaveLoadUI;              // 保存・読込確認用UI
        [SerializeField] private StageEditorEditFileNameUI _editFileNameUI; // ファイル名編集用UI
        [SerializeField] private FileSuggestor _fileNameSuggestor;
        [SerializeField] private TextMeshProUGUI _fileNameTextMesh;
        [SerializeField] private TextMeshProUGUI _editModeTextMesh;
        [SerializeField] private TextMeshProUGUI[] _firstParamTextMesh;
        [SerializeField] private TextMeshProUGUI[] _secondParamTextMesh;

        [Header( "敵パラメータ一覧ウィンドウ" )]
        [SerializeField] private GameObject _enemyParamListPanel;              // EnemyParamList ルート
        [SerializeField] private TextMeshProUGUI _enemyParamHeaderText;        // 見出し(ENEMY の部分は編集中の陣営に置き換えて表示する)
        [SerializeField] private TextMeshProUGUI[] _enemyParamNameTexts;       // 各行の名前テキスト (11要素)
        [SerializeField] private TextMeshProUGUI[] _enemyParamValueTexts;      // 各行の値テキスト  (11要素)
        [SerializeField] private GameObject[] _enemyParamIndicators;           // 各行の選択インジケーター (11要素)

        [Header( "StageProp パラメータ一覧ウィンドウ" )]
        [SerializeField] private GameObject _stagePropParamListPanel;          // StagePropParamList ルート
        [SerializeField] private TextMeshProUGUI[] _stagePropParamNameTexts;   // 各行の名前テキスト (4要素)
        [SerializeField] private TextMeshProUGUI[] _stagePropParamValueTexts;  // 各行の値テキスト  (4要素)
        [SerializeField] private GameObject[] _stagePropParamIndicators;       // 各行の選択インジケーター (4要素)

        private static readonly Color ColorParamSelected   = new Color( 1.0f, 0.95f, 0.2f, 1.0f );  // 選択中：黄
        private static readonly Color ColorParamUnselected = new Color( 0.55f, 0.55f, 0.55f, 1.0f ); // 非選択：グレー
        private static readonly Color ColorValueSelected   = new Color( 0.2f, 1.0f, 0.6f,  1.0f );  // 選択中値：緑
        private static readonly Color ColorValueUnselected = new Color( 0.35f, 0.75f, 1.0f, 1.0f );  // 非選択値：シアン
        private static readonly Color ColorParamDisabled   = new Color( 0.3f, 0.3f, 0.3f, 1.0f );    // 無効：暗いグレー

        private Holder<string> _holdEditFileName;

        // 敵パラメータ一覧の行の配置(表示する行だけを詰めて並べるため、prefab 上の配置から求める)
        private bool  _enemyParamRowLayoutCached = false;
        private float _enemyParamRowTop          = 0.0f;    // 先頭行の位置
        private float _enemyParamRowStep         = 0.0f;    // 行の間隔
        private float _enemyParamPanelMargin     = 0.0f;    // 行以外の部分(見出し・余白)の高さ
        private string _enemyParamHeader         = null;    // 見出しの元の文字列

        public void Init( Holder<string> editFileName )
        {
            _confirmSaveLoadUI.Init();
            _editFileNameUI.Init();
            _fileNameSuggestor.Init( () =>
            {
                // タブキーが押された場合、候補の最上位を入力フィールドにセットする
                var topMostSuggestion = _fileNameSuggestor.GetTopMostSuggestion();
                if( topMostSuggestion != null )
                {
                    var tmp = topMostSuggestion.GetComponentInChildren<TextMeshProUGUI>();
                    if( null != tmp )
                    {
                        // 拡張子を削除した文字列を入力中のInputFieldに代入
                        _editFileNameUI.SetInputFiledText( Path.GetFileNameWithoutExtension( tmp.text ) );
                    }
                }
            } );

            _holdEditFileName = editFileName;
            _fileNameTextMesh.text = _holdEditFileName.Value;
        }

        /// <summary>
        /// 編集可能パラメータの内容を切り替えます
        /// </summary>
        /// <param name="index">エディットモードのインデックス値</param>
        public void SwitchEditParamView( StageEditMode mode )
        {
            int index = ( int ) mode;

            for ( int i = 0; i < _editParams.Length; ++i )
            {
                // EDIT_STAGE_PROP 等、専用の小パネルを持たないモードは要素が null のままなのでスキップする
                if ( _editParams[i] == null ) { continue; }

                _editParams[i].SetActive( i == index );
            }

            if ( mode == StageEditMode.EDIT_ENEMY )
            {
                // EDIT_ENEMY はサブモードに応じて UpdateModeText で毎フレーム制御するため初期は非表示
                _editParamImage.SetActive( false );
                if ( _enemyParamListPanel != null )      _enemyParamListPanel.SetActive( false );
                if ( _stagePropParamListPanel != null )  _stagePropParamListPanel.SetActive( false );
            }
            else if ( mode == StageEditMode.EDIT_STAGE_PROP )
            {
                // EDIT_STAGE_PROP はサブモードに応じて UpdateModeText で毎フレーム制御するため初期は非表示
                _editParamImage.SetActive( false );
                if ( _enemyParamListPanel != null )      _enemyParamListPanel.SetActive( false );
                if ( _stagePropParamListPanel != null )  _stagePropParamListPanel.SetActive( false );
            }
            else
            {
                _editParamImage.SetActive( true );
                if ( _enemyParamListPanel != null )      _enemyParamListPanel.SetActive( false );
                if ( _stagePropParamListPanel != null )  _stagePropParamListPanel.SetActive( false );
            }
        }

        /// <summary>
        /// 通知ビューに表示するテキストを設定します。
        /// </summary>
        /// <param name="word">表示テキスト</param>
        public void SetMessageWord( string word )
        {
            if ( _confirmSaveLoadUI != null )
            {
                _confirmSaveLoadUI.SetMessageText( word );
            }
        }

        /// <summary>
        /// 確認ウィンドウのサイズを更新します。
        /// </summary>
        /// <param name="newSize"></param>
        public void RefreshConfirmWindowSize( in Vector2 newSize )
        {
            _confirmSaveLoadUI.GetComponent<RectTransform>().sizeDelta = newSize;
        }

        public void OpenEditFileName( Action OnComplete )
        {
            _fileNameTextMesh.gameObject.SetActive( false );
            _fileNameSuggestor.StartSuggest();

            _editFileNameUI.Open( _fileNameTextMesh.text,
                ( filename ) => 
                {
                    _fileNameTextMesh.text =_holdEditFileName.Value = filename;
                },
                () =>
                {
                    OnComplete?.Invoke();
                    _fileNameSuggestor.EndSuggest();
                }
            );
        }

        public void CloseEditFileName()
        {
            _fileNameTextMesh.gameObject.SetActive( true );
        }

        /// <summary>
        /// エディット可能パラメータのテキストを更新します。
        /// </summary>
        /// <param name="mode">エディットモード</param>
        /// <param name="refParams">参照パラメータ</param>
        public void UpdateModeText( StageEditMode mode, StageEditRefParams refParams )
        {
            string[] firstParamText = new string[( int ) StageEditMode.NUM]
            {
                ( ( TileType )refParams.SelectedType ).ToString(),
                refParams.Col.ToString(),
                refParams.MaxDeployableUnits.ToString(),
                StageEditRefParams.CharacterParamNames[refParams.SelectedCharacterParamIndex],              // 選択中パラメータ名
                StageEditRefParams.StagePropParamNames[refParams.SelectedStagePropParamIndex],      // 選択中パラメータ名
                StageEditRefParams.BackgroundColorParamNames[refParams.SelectedBackgroundColorParamIndex], // 選択中チャンネル名
            };

            string[] secondParamText = new string[( int ) StageEditMode.NUM]
            {
                refParams.SelectedHeight.ToString(),
                refParams.Row.ToString(),
                "",
                refParams.GetCharacterParamDisplayString( refParams.SelectedCharacterParamIndex ),          // 選択中パラメータ値
                refParams.GetStagePropParamDisplayString( refParams.SelectedStagePropParamIndex ),  // 選択中パラメータ値
                refParams.GetBackgroundColorParamDisplayString( refParams.SelectedBackgroundColorParamIndex ), // 選択中チャンネル値
            };

            _editModeTextMesh.text = GetEditModeTitle( mode, refParams );

            int modeIndex = ( int ) mode;
            if( _firstParamTextMesh != null && modeIndex < _firstParamTextMesh.Length && _firstParamTextMesh[modeIndex] != null && 0 < firstParamText[modeIndex].Length )
            {
                _firstParamTextMesh[modeIndex].text = firstParamText[modeIndex];
            }
            if( _secondParamTextMesh != null && modeIndex < _secondParamTextMesh.Length && _secondParamTextMesh[modeIndex] != null && 0 < secondParamText[modeIndex].Length )
            {
                _secondParamTextMesh[modeIndex].text = secondParamText[modeIndex];
            }

            // EDIT_ENEMY モード中はサブモードに応じてパネル表示を切り替える
            if ( mode == StageEditMode.EDIT_ENEMY )
            {
                bool showEditParam = refParams.CharacterSubModeActive;
                // 新規配置する陣営の選択中は、その一覧と重ならないよう隠す
                bool showParamList = !refParams.IsSelectingCharacterTag && ( refParams.CharacterSubModeActive || refParams.CharacterAtCursor );

                _editParamImage.SetActive( showEditParam );
                if ( _enemyParamListPanel != null ) _enemyParamListPanel.SetActive( showParamList );

                if ( showParamList ) UpdateCharacterParamListView( refParams );
            }

            // EDIT_STAGE_PROP モード中はサブモードに応じてパネル表示を切り替える
            if ( mode == StageEditMode.EDIT_STAGE_PROP )
            {
                bool showEditParam = refParams.StagePropSubModeActive;
                bool showParamList = refParams.StagePropSubModeActive || refParams.StagePropAtCursor;

                _editParamImage.SetActive( showEditParam );
                if ( _stagePropParamListPanel != null ) _stagePropParamListPanel.SetActive( showParamList );

                if ( showParamList ) UpdateStagePropParamListView( refParams );
            }
        }

        /// <summary>
        /// 敵パラメータ一覧ウィンドウの全行テキストと選択ハイライトを更新します。
        /// </summary>
        public void UpdateCharacterParamListView( StageEditRefParams refParams )
        {
            if ( _enemyParamValueTexts == null || _enemyParamNameTexts == null ) return;

            int selected = refParams.SelectedCharacterParamIndex;
            int shownRowCount = 0;

            if ( _enemyParamHeaderText != null )
            {
                _enemyParamHeader ??= _enemyParamHeaderText.text;
                _enemyParamHeaderText.text = _enemyParamHeader.Replace( "ENEMY", refParams.EditingCharacterTag.ToString() );
            }

            for ( int i = 0; i < StageEditRefParams.CharacterParamNames.Length; i++ )
            {
                // 編集中の陣営で扱わない項目の行は隠し、残りの行を詰めて並べる
                bool isShown = refParams.IsCharacterParamShown( i );
                if ( !LayoutCharacterParamRow( i, isShown, shownRowCount ) ) continue;
                if ( !isShown ) continue;
                ++shownRowCount;

                bool isSelected = ( i == selected );
                bool isEnabled  = refParams.IsCharacterParamEnabled( i );   // 現在の設定では無効なパラメータは暗く表示する

                // 値テキスト更新
                if ( i < _enemyParamValueTexts.Length && _enemyParamValueTexts[i] != null )
                {
                    _enemyParamValueTexts[i].text  = refParams.GetCharacterParamDisplayString( i );
                    _enemyParamValueTexts[i].color = !isEnabled ? ColorParamDisabled : isSelected ? ColorValueSelected : ColorValueUnselected;
                }

                // 名前テキストのハイライト
                if ( i < _enemyParamNameTexts.Length && _enemyParamNameTexts[i] != null )
                {
                    _enemyParamNameTexts[i].text  = StageEditRefParams.CharacterParamNames[i];
                    _enemyParamNameTexts[i].color = !isEnabled ? ColorParamDisabled : isSelected ? ColorParamSelected : ColorParamUnselected;
                }

                // 選択インジケーター（▶）の表示切替
                if ( i < _enemyParamIndicators.Length && _enemyParamIndicators[i] != null )
                {
                    _enemyParamIndicators[i].SetActive( isSelected );
                }
            }
        }

        /// <summary>
        /// 編集モードの見出しを返します。味方・敵をまとめて編集する場合は、陣営を限定しない見出しにします
        /// </summary>
        private static string GetEditModeTitle( StageEditMode mode, StageEditRefParams refParams )
        {
            if ( mode == StageEditMode.EDIT_ENEMY && refParams.CanSelectCharacterTag ) return "EDIT CHARACTER";

            return mode.ToString().Replace( '_', ' ' );
        }

        /// <summary>
        /// 敵パラメータ一覧の行の表示と位置を設定し、一覧の高さを表示する行数に合わせます
        /// </summary>
        /// <param name="index">行(パラメータ)のインデックス</param>
        /// <param name="isShown">行を表示するか</param>
        /// <param name="shownRowIndex">表示する行の中での並び順</param>
        /// <returns>行が存在するか</returns>
        private bool LayoutCharacterParamRow( int index, bool isShown, int shownRowIndex )
        {
            if ( index >= _enemyParamNameTexts.Length || _enemyParamNameTexts[index] == null ) return false;

            CacheCharacterParamRowLayout();

            var row = ( RectTransform ) _enemyParamNameTexts[index].transform.parent;
            row.gameObject.SetActive( isShown );
            if ( !isShown ) return true;

            row.anchoredPosition = new Vector2( row.anchoredPosition.x, _enemyParamRowTop - _enemyParamRowStep * shownRowIndex );

            var panel = ( RectTransform ) _enemyParamListPanel.transform;
            panel.sizeDelta = new Vector2( panel.sizeDelta.x, _enemyParamPanelMargin + _enemyParamRowStep * ( shownRowIndex + 1 ) );
            return true;
        }

        private void CacheCharacterParamRowLayout()
        {
            if ( _enemyParamRowLayoutCached ) return;

            var firstRow = ( RectTransform ) _enemyParamNameTexts[0].transform.parent;
            var secondRow = ( RectTransform ) _enemyParamNameTexts[1].transform.parent;
            var panel = ( RectTransform ) _enemyParamListPanel.transform;

            _enemyParamRowTop       = firstRow.anchoredPosition.y;
            _enemyParamRowStep      = firstRow.anchoredPosition.y - secondRow.anchoredPosition.y;
            _enemyParamPanelMargin  = panel.sizeDelta.y - _enemyParamRowStep * _enemyParamNameTexts.Length;
            _enemyParamRowLayoutCached = true;
        }

        /// <summary>
        /// StageProp パラメータ一覧ウィンドウの全行テキストと選択ハイライトを更新します。
        /// </summary>
        public void UpdateStagePropParamListView( StageEditRefParams refParams )
        {
            if ( _stagePropParamValueTexts == null || _stagePropParamNameTexts == null ) return;

            int selected = refParams.SelectedStagePropParamIndex;

            for ( int i = 0; i < StageEditRefParams.StagePropParamNames.Length; i++ )
            {
                bool isSelected = ( i == selected );

                if ( i < _stagePropParamValueTexts.Length && _stagePropParamValueTexts[i] != null )
                {
                    _stagePropParamValueTexts[i].text  = refParams.GetStagePropParamDisplayString( i );
                    _stagePropParamValueTexts[i].color = isSelected ? ColorValueSelected : ColorValueUnselected;
                }

                if ( i < _stagePropParamNameTexts.Length && _stagePropParamNameTexts[i] != null )
                {
                    _stagePropParamNameTexts[i].text  = StageEditRefParams.StagePropParamNames[i];
                    _stagePropParamNameTexts[i].color = isSelected ? ColorParamSelected : ColorParamUnselected;
                }

                if ( _stagePropParamIndicators != null && i < _stagePropParamIndicators.Length && _stagePropParamIndicators[i] != null )
                {
                    _stagePropParamIndicators[i].SetActive( isSelected );
                }
            }
        }

        public bool HasSuggestions()
        {
            return _fileNameSuggestor.GetTopMostSuggestion() != null;
        }

        public ConfirmUI GetConfirmSaveLoadUI()
        {
            return _confirmSaveLoadUI;
        }
    }
}

#endif // UNITY_EDITOR