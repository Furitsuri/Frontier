#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Frontier.Sound
{
    /// <summary>
    /// SoundEffectDataのInspectorに試聴ボタンを追加します。
    /// プレイモードに入らずに、編集中の音量・音程を反映した音をその場で確認するためのものです
    /// (オプションのSE音量は反映しません)
    /// </summary>
    [CustomEditor( typeof( SoundEffectData ) )]
    public class SoundEffectDataEditor : Editor
    {
        private AudioSource _previewSource = null;  // 試聴用のAudioSource(シーンには保存されず、ヒエラルキーにも表示されない)

        private void OnDisable()
        {
            if( _previewSource != null ) { DestroyImmediate( _previewSource.gameObject ); }
            _previewSource = null;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            // 複数選択時はどのアセットを鳴らすか定まらないため、試聴の対象外とする
            if( serializedObject.isEditingMultipleObjects ) { return; }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField( "試聴", EditorStyles.boldLabel );

            var data        = ( SoundEffectData ) target;
            var clips       = serializedObject.FindProperty( "_clips" );
            float minPitch  = serializedObject.FindProperty( "_minPitch" ).floatValue;
            float maxPitch  = serializedObject.FindProperty( "_maxPitch" ).floatValue;

            using( new EditorGUILayout.HorizontalScope() )
            {
                if( GUILayout.Button( "再生(ゲーム中と同じ)" ) ) { Play( data.PickClip(), data.PickPitch() ); }
                if( GUILayout.Button( "停止", GUILayout.Width( 60f ) ) && _previewSource != null ) { _previewSource.Stop(); }
            }

            for( int i = 0; i < clips.arraySize; ++i )
            {
                var clip = clips.GetArrayElementAtIndex( i ).objectReferenceValue as AudioClip;
                if( clip == null ) { continue; }

                using( new EditorGUILayout.HorizontalScope() )
                {
                    EditorGUILayout.LabelField( new GUIContent( clip.name, clip.name ), GUILayout.MinWidth( 40f ) );   // Inspectorの幅が狭い場合は、ボタンを優先して名前の欄を縮める
                    if( GUILayout.Button( $"最低 {minPitch:F2}" ) ) { Play( clip, minPitch ); }
                    if( GUILayout.Button( "元の音程" ) )             { Play( clip, 1f ); }
                    if( GUILayout.Button( $"最高 {maxPitch:F2}" ) ) { Play( clip, maxPitch ); }
                }
            }
        }

        /// <summary>
        /// 指定のクリップを、設定中の音量で試聴します(再生中の音は止めます)
        /// </summary>
        private void Play( AudioClip clip, float pitch )
        {
            if( clip == null ) { return; }

            if( _previewSource == null )
            {
                var previewObject = EditorUtility.CreateGameObjectWithHideFlags( "SE_Preview", HideFlags.HideAndDontSave, typeof( AudioSource ) );
                _previewSource              = previewObject.GetComponent<AudioSource>();
                _previewSource.playOnAwake  = false;
                _previewSource.spatialBlend = 0f;
            }

            _previewSource.clip     = clip;
            _previewSource.volume   = ( ( SoundEffectData ) target ).Volume;
            _previewSource.pitch    = pitch;
            _previewSource.Play();
        }
    }
}
#endif // UNITY_EDITOR
