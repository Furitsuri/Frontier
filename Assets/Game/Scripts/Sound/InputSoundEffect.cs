using Frontier.Registries;
using System;
using Zenject;

namespace Frontier.Sound
{
    /// <summary>
    /// 入力を受け付けた際に、入力の種類(カーソル移動・決定・キャンセル)に応じた操作音を鳴らします。
    /// 各ステートの入力受付処理がtrueを返した(=入力によって何かが起きた)ことをInputFacade.InputAcceptedで受け取るため、
    /// 個々の画面に操作音の処理を書く必要はありません。各シーンのinstallerがNonLazyでバインドし、シーンの終了時に購読を解除します
    /// </summary>
    public class InputSoundEffect : IInitializable, IDisposable
    {
        [Inject] private InputFacade _inputFcd          = null;
        [Inject] private SoundEffectPlayer _sePlayer    = null;
        [Inject] private PrefabRegistry _prefabReg      = null;

        public void Initialize()
        {
            _inputFcd.InputAccepted += OnInputAccepted;
        }

        public void Dispose()
        {
            _inputFcd.InputAccepted -= OnInputAccepted;
        }

        private void OnInputAccepted( InputCode code, GuideIcon icon )
        {
            _sePlayer.Play( GetSe( code, icon ) );
        }

        /// <summary>
        /// 入力に対応する操作音を返します(対応する音が無い入力はnull)
        /// </summary>
        private SoundEffectData GetSe( InputCode code, GuideIcon icon )
        {
            switch( icon )
            {
                case GuideIcon.ALL_CURSOR:
                case GuideIcon.VERTICAL_CURSOR:
                case GuideIcon.HORIZONTAL_CURSOR:
                    // ステージ上のグリッドカーソルの移動(GridCursorInputCodeで生成)は、メニューの選択移動と分けて控えめな音にする
                    return ( code.RepeatDelayType == InputRepeatDelayType.GridCursor ) ? _prefabReg.UiGridCursorSe : _prefabReg.UiCursorSe;
                case GuideIcon.CONFIRM: return _prefabReg.UiConfirmSe;
                case GuideIcon.CANCEL:  return _prefabReg.UiCancelSe;
                default:                return null;
            }
        }
    }
}
