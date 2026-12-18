using System;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// キャラクター編集の1項目の、名前・値の範囲・参照先です。
    /// キャラクターの新規配置と配置済みの編集で、同じ項目の定義を共有するために使います(StageEditRefParams.CreateCharacterParamDescriptors)
    /// </summary>
    public class CharacterParamDescriptor
    {
        public string Name          { get; }
        public int Min              { get; }
        public int Max              { get; }
        public Func<int> Getter     { get; }
        public Action<int> Setter   { get; }

        public CharacterParamDescriptor( string name, int min, int max, Func<int> getter, Action<int> setter )
        {
            Name    = name;
            Min     = min;
            Max     = max;
            Getter  = getter;
            Setter  = setter;
        }

        /// <summary>
        /// 値を指定量だけ増減させます(範囲内に収めます)
        /// </summary>
        public void Add( int amount )
        {
            Setter( Math.Clamp( Getter() + amount, Min, Max ) );
        }

        public bool CanDecrease() => Min < Getter();
        public bool CanIncrease() => Getter() < Max;
    }
}

#endif // UNITY_EDITOR
