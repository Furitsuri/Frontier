using UnityEngine;

/// <summary>
/// Resources配下の設定アセットを、最初の参照時に一度だけ読み込んで保持します。
/// 見つからない場合は、エラーを一度だけ出力し、以降はnullを返します
/// </summary>
/// <typeparam name="T">アセットの型</typeparam>
public class ResourceAsset<T> where T : Object
{
    private readonly string _path;
    private T _asset        = null;
    private bool _isLoaded  = false;

    /// <param name="path">Resources配下からのパス</param>
    public ResourceAsset( string path )
    {
        _path = path;
    }

    /// <summary>
    /// アセットを取得します(見つからない場合はnull)
    /// </summary>
    public T Get()
    {
        if( !_isLoaded )
        {
            _isLoaded   = true;
            _asset      = Resources.Load<T>( _path );
            if( _asset == null ) { Debug.LogError( $"[{typeof( T ).Name}] 設定が見つかりません: Resources/{_path}" ); }
        }

        return _asset;
    }
}
