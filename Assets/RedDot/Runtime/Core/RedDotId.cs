using System;

namespace RedDotFramework
{
    [Serializable]
    public readonly struct RedDotId : IEquatable<RedDotId>, IComparable<RedDotId>
    {
        public static readonly RedDotId None = new RedDotId(0);

        public int Value { get; }

        public bool IsValid => Value != 0;

        public RedDotId(int value)
        {
            Value = value;
        }

        public bool Equals(RedDotId other)
        {
            return Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return obj is RedDotId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Value;
        }

        public int CompareTo(RedDotId other)
        {
            return Value.CompareTo(other.Value);
        }

        public override string ToString()
        {
            return Value.ToString();
        }

        public static implicit operator RedDotId(int value)
        {
            return new RedDotId(value);
        }

        public static implicit operator int(RedDotId id)
        {
            return id.Value;
        }

        public static bool operator ==(RedDotId left, RedDotId right)
        {
            return left.Value == right.Value;
        }

        public static bool operator !=(RedDotId left, RedDotId right)
        {
            return left.Value != right.Value;
        }
    }
}
