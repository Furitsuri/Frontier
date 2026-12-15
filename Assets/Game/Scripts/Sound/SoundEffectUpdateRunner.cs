using System;
using UnityEngine;

namespace Frontier.Sound
{
    /// <summary>
    /// MonoBehaviourではないSoundEffectPlayerへ、毎フレームの更新タイミングを渡します(フェードアウトの進行に使用します)
    /// </summary>
    public class SoundEffectUpdateRunner : MonoBehaviour
    {
        public Action OnUpdate { get; set; }

        private void Update()
        {
            OnUpdate?.Invoke();
        }
    }
}
