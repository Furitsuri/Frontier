using System;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// キャラクター編集の1項目の、値の範囲・参照先です。
    /// キャラクターの新規配置と配置済みの編集で、同じ項目の定義を共有するために使います(StageEditRefParams.CreateCharacterParamDescriptors)
    /// </summary>
    public class CharacterParamDescriptor
    {
        public int Min              { get; }
        public int Max              { get; }
        public Func<int> Getter     { get; }
        public Action<int> Setter   { get; }

        // 範囲内の値のうち、選択出来る値かどうかの判定(nullの場合は範囲内の全ての値を選択出来る)
        private readonly Func<int, bool> _isSelectable;

        public CharacterParamDescriptor( int min, int max, Func<int> getter, Action<int> setter, Func<int, bool> isSelectable = null )
        {
            _isSelectable = isSelectable;
            Min     = min;
            Max     = max;
            Getter  = getter;
            Setter  = setter;
        }

        /// <summary>
        /// 値の表示のみを行い、増減出来ない項目を作成します(他の項目等から自動で決まる値に使います)
        /// </summary>
        public static CharacterParamDescriptor CreateReadOnly( Func<int> getter )
        {
            return new CharacterParamDescriptor( 0, 0, getter, v => { }, v => false );
        }

        /// <summary>
        /// 値を指定量だけ増減させます(範囲内に収めます)。
        /// 選択出来ない値がある項目の場合は、増減の方向にある最も近い選択出来る値へ変更します(無ければ変更しません)
        /// </summary>
        public void Add( int amount )
        {
            if ( _isSelectable != null )
            {
                if ( TryFindSelectable( Math.Sign( amount ), out int value ) ) { Setter( value ); }
                return;
            }

            Setter( Math.Clamp( Getter() + amount, Min, Max ) );
        }

        public bool CanDecrease() => _isSelectable != null ? TryFindSelectable( -1, out _ ) : Min < Getter();
        public bool CanIncrease() => _isSelectable != null ? TryFindSelectable( 1, out _ ) : Getter() < Max;

        private bool TryFindSelectable( int direction, out int value )
        {
            for ( value = Getter() + direction; direction != 0 && Min <= value && value <= Max; value += direction )
            {
                if ( _isSelectable( value ) ) { return true; }
            }

            return false;
        }
    }
}

#endif // UNITY_EDITOR
