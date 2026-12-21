using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 入力ガイド表示における各ガイド部分です。
/// ガイドはスプライトと説明文で構成されており、ガイド自体の登録や描画幅などを決定します。
/// ガイド自体の座標はスクリプトからではなくInputGuidePresenterのInspectorでHorizontal Layout Groupを用いて設定しています。
/// </summary>
public class InputGuideUI : UiMonoBehaviour
{
    /// <summary>
    /// キーのアイコンとその説明文の構造体
    /// </summary>
    public struct InputGuide
    {
        public GuideIcon[] _icons;                  // キーアイコン
        public InputCodeStringWrapper _explWrapper; // アイコンに対する説明文

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="icon">ガイドスプライトのアイコンタイプ</param>
        /// <param name="explanation">キーに対する説明文</param>
        public InputGuide( GuideIcon[] icons, InputCodeStringWrapper explWrapper )
        {
            _icons          = icons;
            _explWrapper    = explWrapper;
        }
    }

    /// <summary>
    /// このクラスをアタッチしたUnityオブジェクトにおいて、
    /// その子に該当するオブジェクト達のインデックスが、何のオブジェクトを示すかの種類を表します
    /// UnityEditor側で編集した場合は、必ずこちらも変更する必要があります
    /// </summary>
    private enum ChildIndex
    {
        SPRITE = 0, // スプライトオブジェクト
        TEXT,       // テキスト(ガイドの説明文)オブジェクト

        NUM,
    }

    [Header( "ガイドUIスプライト" )]
    [SerializeField] private List<SpriteRenderer> GuideSpriteRenderers = new List<SpriteRenderer>();

    [Header( "説明テキスト" )]
    [SerializeField] private TextMeshProUGUI GuideExplanation;

    public InputGuide InputGuideValue { get; private set; }     // 値保持
    private string _shownExplanation;                           // 現在表示している説明文
    private RectTransform _rectTransform;                       // 入力ガイドの枠UI
    private HorizontalLayoutGroup _layoutGrp;                   // アイコンと説明文の位置調整に用いるレイアウトグループ
    private GameObject[] _childrenObjects;                      // 子のオブジェクト

    /// <summary>
    /// 説明文が登録元で変更されている場合に、表示とガイド幅へ反映します
    /// </summary>
    /// <returns>説明文が変更されたか</returns>
    public bool RefreshExplanation()
    {
        if( _shownExplanation == InputGuideValue._explWrapper.Explanation ) { return false; }

        ApplyExplanation();

        return true;
    }

    /// <summary>
    /// キーガイドを設定します
    /// <param name="sprites">参照するスプライト配列</param>
    /// <param name="guide">このUIに設定するガイド情報</param>
    /// </summary>
    public void Register( Sprite[] sprites, InputGuide guide )
    {
        InputGuideValue = guide;
        for( int i = 0; i < InputGuideValue._icons.Length; ++i )
        {
            // プレハブ上ではGuideSpriteRendererに対して1つのスプライトしか設定していないため、必要に応じてListに要素を加算する
            if( GuideSpriteRenderers.Count <= i )
            {
                SpriteRenderer newSpriteRenderer = Instantiate( GuideSpriteRenderers[0] );
                newSpriteRenderer.transform.SetParent( this.gameObject.transform, false );
                newSpriteRenderer.transform.SetSiblingIndex( i );

                GuideSpriteRenderers.Add( newSpriteRenderer );
            }
            GuideSpriteRenderers[i].sprite = sprites[( int ) InputGuideValue._icons[i]];
        }

        // Z軸の位置を0に設定, スケール値を1に設定
        transform.localPosition     = new Vector3( transform.localPosition.x, transform.localPosition.y, 0f );
        _rectTransform.localScale   = Vector3.one;

        InitTextMeshSetting();  // 説明文の文字の大きさなどの設定を初期化
        ApplyExplanation();     // 説明文を表示し、ガイド幅を調整
    }

    public void Unregister()
    {
        for( int i = 1; i < GuideSpriteRenderers.Count; ++i )
        {
            Destroy( GuideSpriteRenderers[i].gameObject );
            GuideSpriteRenderers.RemoveAt( i );
        }
        GuideExplanation.text = string.Empty;
    }

    /// <summary>
    /// スプライトの描画優先度を設定します
    /// </summary>
    /// <param name="order">優先度値</param>
    public void SetSpriteSortingOrder( int order )
    {
        if( GuideSpriteRenderers != null )
        {
            for( int i = 0; i < GuideSpriteRenderers.Count; ++i )
            {
                GuideSpriteRenderers[i].sortingOrder = order;
            }
        }
        else
        {
            Debug.LogError( "GuideSpriteRenderer is not assigned in InputGuideUI." );
        }
    }

    /// <summary>
    /// 指定したスプライトのアクティブ設定を行います
    /// </summary>
    /// <param name="spriteIndex">RegistterInputCodes()で登録したスプライトにおけるインデックス</param>
    /// <param name="isActive">アクティブ設定</param>
    public void SetSpriteRendererActive( int spriteIndex, bool isActive )
    {
        GuideSpriteRenderers[spriteIndex].gameObject.SetActive( isActive );
    }

    /// <summary>
    /// 指定したインデックスのスプライトがアクティブかを取得します
    /// </summary>
    /// <param name="spriteIndex">RegistterInputCodes()で登録したスプライトにおけるインデックス</param>
    /// <returns>表示がアクティブか否か</returns>
    public bool GetSpriteRendererActive( int spriteIndex )
    {
        return GuideSpriteRenderers[spriteIndex].gameObject.activeSelf;
    }

    public override void Setup()
    {
        base.Setup();

        // 子のオブジェクトを取得
        _childrenObjects = new GameObject[( int ) ChildIndex.NUM];
        for( int i = 0; i < ( int ) ChildIndex.NUM; ++i )
        {
            Transform childTransform = transform.GetChild( i );

            Debug.Assert( childTransform != null, $"Not Found : Child of \"{Enum.GetValues( typeof( ChildIndex ) ).GetValue( i ).ToString()}\"." );

            _childrenObjects[i] = childTransform.gameObject;
        }

        _rectTransform = gameObject.GetComponent<RectTransform>();

        Debug.Assert( _rectTransform != null, "GetComponent of \"RectTransform\" failed." );

        _layoutGrp = gameObject.GetComponent<HorizontalLayoutGroup>();

        Debug.Assert( _layoutGrp != null, "GetComponent of \"HorizontalLayoutGroup\" failed." );
    }

    /// <summary>
    /// TextMeshProのパラメータを初期化します
    /// </summary>
    private void InitTextMeshSetting()
    {
        GuideExplanation.enableAutoSizing = true;
        GuideExplanation.fontSizeMin = Constants.GUIDE_TEXT_MIN_SIZE;
        GuideExplanation.fontSizeMax = Constants.GUIDE_TEXT_MAX_SIZE;
        GuideExplanation.enableWordWrapping = true;
        GuideExplanation.overflowMode = TextOverflowModes.Truncate;
    }

    /// <summary>
    /// 登録元の説明文を表示し、その長さに合わせてガイド幅を調整します
    /// </summary>
    private void ApplyExplanation()
    {
        _shownExplanation       = InputGuideValue._explWrapper.Explanation;
        GuideExplanation.text   = _shownExplanation;

        AdjustWidth();
    }

    /// <summary>
    /// 表示する文字列やスプライトに応じて、ガイド幅の長さを調整します
    /// </summary>
    private void AdjustWidth()
    {
        var spriteRectTransform = _childrenObjects[( int ) ChildIndex.SPRITE].GetComponent<RectTransform>();
        Debug.Assert( spriteRectTransform != null, "GetComponent of \"RectTransform in sprite\" failed." );
        var textPosX = spriteRectTransform.localScale.x + Constants.SPRITE_TEXT_SPACING_ON_KEY_GUIDE;

        var textRectTransform = _childrenObjects[( int ) ChildIndex.TEXT].GetComponent<RectTransform>();
        Debug.Assert( textRectTransform != null, "GetComponent of \"RectTransform in text\" failed." );
        textRectTransform.anchoredPosition = new Vector2( textPosX, 0 );
        textRectTransform.SetSizeWithCurrentAnchors( RectTransform.Axis.Horizontal, GuideExplanation.preferredWidth );

        // アイコンが複数ある場合、2つ目以降はレイアウトグループの間隔ずつ並んで説明文を右へ押し出すため、その分も幅に含める
        var additionalIconsWidth = _layoutGrp.spacing * ( InputGuideValue._icons.Length - 1 );

        var guideWidth = textPosX + additionalIconsWidth + textRectTransform.sizeDelta.x;
        _rectTransform.sizeDelta = new Vector2( guideWidth, _rectTransform.sizeDelta.y );
    }
}