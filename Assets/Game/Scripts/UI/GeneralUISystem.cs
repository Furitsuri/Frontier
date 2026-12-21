using Frontier.UI;
using UnityEngine;

namespace Frontier
{
    public class GeneralUISystem : MonoBehaviour
    {
        [Header( "InputGuide" )]
        public InputGuideBarUI InputGuideView;     // 入力ガイド表示

        [Header( "Tutorial" )]
        public TutorialUI TutorialView;             // チュートリアルUI

        [Header( "CharacterStatuts" )]
        public StatusUI CharacterStatusView;        // キャラクターステータスUI

        [Header( "ToolTip" )]
        public TooltipUI ToolTipView;               // ツールチップUI

        [Header( "Option" )]
        public OptionUI OptionView;                 // オプションUI

        [Header( "SaveLoad" )]
        public SaveLoadUI SaveLoadView;              // セーブ/ロードUI

        [Header( "TroopEdit" )]
        public TroopEditUI TroopEditView;            // 部隊編集UI

        [Header( "Header" )]
        public GeneralHeaderUI HeaderView;           // 画面上部の全幅に常時表示するHUD(所持アニマ・部隊人数)

        [Header( "TalkWindow" )]
        public TalkWindowUI TalkWindowView;          // 話者名+セリフ+ポートレートを表示する汎用ウィンドウ

        [Header( "Confirm" )]
        public ConfirmUI ConfirmView;                // YES/NOの二者択一を求める汎用の確認ウィンドウ

        [Header( "BlurOverlay" )]
        public ScreenBlurOverlayView BlurOverlayView;   // 画面全体をぼかし+単色で覆う汎用オーバーレイ(確認画面等で奥の表示から注意を逸らす)

        void Awake()
        {
            if( null == GetComponent<Canvas>() )
            {
                LogHelper.LogError( "Canvas component is missing on GeneralUISystem GameObject." );
            }
        }

        public void Setup()
        {
            InputGuideView?.Setup();
            TutorialView?.Setup();
            CharacterStatusView?.Setup();
            ToolTipView?.Setup();
            OptionView?.Setup();
            SaveLoadView?.Setup();
            TroopEditView?.Setup();
            HeaderView?.Setup();
            TalkWindowView?.Setup();
            ConfirmView?.Setup();
            BlurOverlayView?.Setup();
        }

        public Vector2 GetScreenSize()
        {
            RectTransform canvasRect = GetComponentInParent<Canvas>().GetComponent<RectTransform>();
            return canvasRect.sizeDelta;
        }
    }
}