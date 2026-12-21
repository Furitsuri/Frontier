using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 入力処理全体のファサード。シーンを跨いで永続化するシングルトン。
/// 実体である InputHandler は初回の Setup() でのみ生成し、DontDestroyOnLoad で保持する。
/// 入力ガイドUI(InputGuidePresenter)は IUiSystem を持つシーン(GameMain等)でのみ DI 経由で生成して渡す想定で、
/// 渡さない場合(IUiSystem を持たないシーン)はガイド表示なしで入力処理のみ行う。
/// </summary>
public class InputFacade
{
    private static InputFacade _instance = null;
    public static InputFacade Instance => _instance ??= new InputFacade();

    private InputHandler _inputHdlr             = null;
    private InputGuidePresenter _inputGuideView = null;
    private List<InputCode> _inputCodes         = new List<InputCode>();
    private List<InputCode> _suspendedInputCodes = new List<InputCode>();   // SuspendInputCodes()で退避中の入力コード

    /// <summary>
    /// 入力を受け付けた(受付処理がtrueを返した)際に、その入力コードと押されたガイドアイコンを通知します。
    /// 操作音(InputSoundEffect)など、入力の種類に応じた共通の反応に使用します
    /// </summary>
    public event System.Action<InputCode, GuideIcon> InputAccepted;

    private InputFacade() { }

    /// <summary>
    /// 入力処理本体をセットアップします。
    /// </summary>
    /// <param name="inputGuideView">
    /// 入力ガイドUIの表示制御クラス。IUiSystem を持つシーンから DI 経由で生成して渡す。
    /// 渡さない(null)場合は入力ガイドを表示せず、入力処理のみ行う。
    /// </param>
    public void Setup( InputGuidePresenter inputGuideView = null )
    {
        // シーン切り替えをまたいで古い入力コードが残らないようにする
        UnregisterInputCodes();

        if ( _inputHdlr == null )
        {
            var go = new GameObject( nameof( InputHandler ) );
            Object.DontDestroyOnLoad( go );
            _inputHdlr = go.AddComponent<InputHandler>();
            _inputHdlr.Setup( ( code, icon ) => InputAccepted?.Invoke( code, icon ) );
        }

        _inputGuideView = inputGuideView;
        _inputGuideView?.Setup();
    }

    public void Init()
    {
        // 入力コード情報を受け渡す
        _inputHdlr.Init( _inputGuideView, _inputCodes );
        _inputGuideView?.Init( _inputCodes );
    }

    /// <summary>
    /// 判定対象となる入力コードを初期化します
    /// Iconは変更しないため、そのままにします
    /// </summary>
    public void UnregisterInputCodes()
    {
        DisposeInputCodes( _inputCodes );
        DisposeInputCodes( _suspendedInputCodes );
    }

    private static void DisposeInputCodes( List<InputCode> codes )
    {
        foreach( InputCode code in codes )
        {
            code.Dispose();
        }

        codes.Clear();
    }

    /// <summary>
    /// 指定するハッシュ値と一致する登録済みの入力コードを解除します。退避中のものも対象とします。
    /// </summary>
    /// <param name="hashCode">ハッシュ値</param>
    public void UnregisterInputCodes( int hashCode )
    {
        DisposeInputCodes( _inputCodes, hashCode );
        DisposeInputCodes( _suspendedInputCodes, hashCode );
    }

    private static void DisposeInputCodes( List<InputCode> codes, int hashCode )
    {
        codes.RemoveAll( code =>
        {
            if( code.RegisterClassHashCode == hashCode )
            {
                code.Dispose();

                return true;
            }

            return false;
        } );
    }

    /// <summary>
    /// 登録済みの全ての入力コードを一時的に退避し、受付とガイド表示の対象から外します。
    /// 登録元に関わらず他の操作を全て止める画面(デバッグメニュー等)を開く際に使用し、閉じる際にResumeInputCodes()で戻してください
    /// </summary>
    public void SuspendInputCodes()
    {
        _suspendedInputCodes.AddRange( _inputCodes );
        _inputCodes.Clear();
    }

    /// <summary>
    /// SuspendInputCodes()で退避した入力コードを、登録済みの状態に戻します
    /// </summary>
    public void ResumeInputCodes()
    {
        var codes = _suspendedInputCodes.ToArray();
        _suspendedInputCodes.Clear();

        RegisterInputCodes( codes );
    }

    /// <summary>
    /// 既に登録済みの入力コードはそのままに、
    /// 現在のゲーム遷移において有効にしたい入力コードを、画面上に表示するガイドUIと併せて登録します。
    /// また、そのキーを押下した際の処理をコールバックとして登録します。
    /// </summary>
    /// <param name="args">登録するアイコン、その説明文、及び押下時に対応する処理の関数コールバック</param>
    public void RegisterInputCodes( params InputCode[] args )
    {
        foreach( var arg in args )
        {
            if( arg == null ) { continue; }

            // 既に登録済みのガイドアイコンで入力コードが登録されている場合はエラー
            // (どちらかがアイコンの共存を明示的に許容している場合を除く)
            foreach( var code in _inputCodes )
            {
                if( code.Icons.First() == arg.Icons.First() && !code.AllowsSharedIcon && !arg.AllowsSharedIcon )
                {
                    LogHelper.LogError( $"InputCode is already registered. Icon: {arg.Icons.First()}, Explanation: {arg.Explanation}" );
                }
            }

            _inputCodes.Add( arg );
        }

        _inputCodes.Sort( ( a, b ) => a.Icons.First().CompareTo( b.Icons.First() ) );

        // ガイドアイコンを登録
        _inputGuideView?.RegisterInputGuides();
    }

    /// <summary>
    /// 既に登録済みの入力コードはそのままに、
    /// 現在のゲーム遷移において有効にしたい入力コードを登録します。
    /// isGuideVisible に false を指定した場合、入力受付は通常通り行いますが、
    /// 画面上への入力ガイドの表示は行いません。
    /// </summary>
    /// <param name="isGuideVisible">登録する入力コードのガイドを画面に表示するか</param>
    /// <param name="args">登録するアイコン、その説明文、及び押下時に対応する処理の関数コールバック</param>
    public void RegisterInputCodes( bool isGuideVisible, params InputCode[] args )
    {
        foreach( var arg in args )
        {
            if( arg == null ) { continue; }

            arg.IsGuideVisible = isGuideVisible;
        }

        RegisterInputCodes( args );
    }

    /// <summary>
    /// 登録している入力コードを初期化した上で、
    /// 現在のゲーム遷移において有効とする操作入力を画面上に表示するガイドUIと併せて登録します。
    /// また、そのキーを押下した際の処理をコールバックとして登録します。
    /// </summary>
    /// <param name="args">登録するアイコン、その説明文、及び押下時に対応する処理の関数コールバック</param>
    public void ReRegisterInputCodes( InputCode[] args )
    {
        UnregisterInputCodes();

        RegisterInputCodes( args );
    }

    /// <summary>
    /// 入力コードのインターバル時間をリセットします。
    /// </summary>
    private void ResetIntervalTimeOnInputCodes()
    {
        for( int i = 0; i < _inputCodes.Count; ++i )
        {
            _inputCodes[i].ResetIntervalTime();
        }
    }

    /// <summary>
    /// 常時入力受付可能を示します
    /// </summary>
    /// <returns></returns>
    static public bool CanBeAcceptAlways()
    {
        return true;
    }

    /// <summary>
    /// CONFIRMが現在押しっぱなしになっているかを返します。
    /// 入力コードの登録状況やCONFIRMの抑止状態に関わらず、実際のボタンの状態を返します
    /// </summary>
    public bool IsConfirmHeld()
    {
        return _inputHdlr != null && _inputHdlr.IsConfirmHeld();
    }

    /// <summary>
    /// CONFIRMが一度離されるまでの間、各入力コードへのCONFIRM入力を無効化します
    /// </summary>
    public void SuppressConfirmUntilReleased()
    {
        _inputHdlr?.SuppressConfirmUntilReleased();
    }

    /// <summary>
    /// CONFIRMを受け付ける入力コードのうち、現時点で入力受付が有効なものが存在するかを返します。
    /// 存在しない場合は、ユーザーの決定操作を必要としない場面(演出の再生中や敵の行動中等)であるとみなせます
    /// </summary>
    /// <param name="excludeHashCode">判定から除外する入力コードの登録元ハッシュ値(自身の有効判定から呼び出す場合の再帰防止用)</param>
    public bool IsAnyConfirmInputEnabled( int? excludeHashCode = null )
    {
        foreach( var code in _inputCodes )
        {
            if( code.EnableCbs == null ) { continue; }
            if( excludeHashCode.HasValue && code.RegisterClassHashCode == excludeHashCode.Value ) { continue; }

            for( int i = 0; i < code.Icons.Length; ++i )
            {
                if( code.Icons[i] != GuideIcon.CONFIRM ) { continue; }

                // 同時入力の場合は先頭の有効判定コールバックのみを持つ
                var enableCb = code.IsSimultaneousInput ? code.EnableCbs[0] : code.EnableCbs[i];
                if( enableCb != null && enableCb() ) { return true; }
            }
        }

        return false;
    }

    /// <summary>
    /// 入力ガイドバー全体の表示可否を切り替えます(オプション設定用)。
    /// 入力コードの登録・受付処理自体には影響しません。
    /// </summary>
    /// <param name="visible">表示するか</param>
    public void SetGuideVisible( bool visible )
    {
        _inputGuideView?.SetGuideVisible( visible );
    }

    /// <summary>
    /// 入力ガイドバーが使用しているのと同じGuideIconスプライトを取得します。
    /// 会話ウィンドウ形式の確認画面でのSUB1/SUB2アイコン表示等、ガイドバー以外の箇所で
    /// 同じアイコンを流用したい場合に使用します。入力ガイドUIを持たないシーンではnullを返します。
    /// </summary>
    public Sprite GetGuideIconSprite( GuideIcon icon )
    {
        return _inputGuideView?.GetIconSprite( icon );
    }
}
