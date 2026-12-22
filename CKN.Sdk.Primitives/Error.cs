using System;
using System.Diagnostics.CodeAnalysis;

namespace CKN.Sdk.Primitives
{
    /// <summary>
    /// Describes why an operation failed: a stable, machine-readable <see cref="Code"/> and a human-readable
    /// <see cref="Message"/>.
    /// </summary>
    /// <remarks>
    /// Codes are part of the public contract of the API that returns them (for example <c>buildcode.bad-checksum</c>),
    /// so callers can map them to UI text or telemetry without parsing messages. <c>default(Error)</c> is
    /// <see cref="None"/> and means "no error".
    /// </remarks>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Consumers are C# only (Unity has no Visual Basic); the name matches CKN.Sdk.Core's Error type.")]
    public readonly struct Error : IEquatable<Error>
    {
        /// <summary>Creates an error.</summary>
        /// <param name="code">Stable machine-readable code; must not be null or empty.</param>
        /// <param name="message">Human-readable description; <see langword="null"/> becomes an empty string.</param>
        /// <exception cref="ArgumentException"><paramref name="code"/> is null or empty.</exception>
        public Error(string code, string? message)
        {
            Guard.NotNullOrEmpty(code, nameof(code));
            Code = code;
            Message = message ?? string.Empty;
        }

        /// <summary>The value that represents "no error".</summary>
        public static Error None => default;

        /// <summary>Stable machine-readable code, or <see langword="null"/> for <see cref="None"/>.</summary>
        public string? Code { get; }

        /// <summary>Human-readable description, or <see langword="null"/> for <see cref="None"/>.</summary>
        public string? Message { get; }

        /// <summary><see langword="true"/> when this value is <see cref="None"/>.</summary>
        public bool IsNone => Code is null;

        /// <summary>Compares two errors by code and message (ordinal).</summary>
        public static bool operator ==(Error left, Error right) => left.Equals(right);

        /// <summary>Compares two errors by code and message (ordinal).</summary>
        public static bool operator !=(Error left, Error right) => !left.Equals(right);

        /// <inheritdoc />
        public bool Equals(Error other) =>
            string.Equals(Code, other.Code, StringComparison.Ordinal) &&
            string.Equals(Message, other.Message, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Error other && Equals(other);

        /// <inheritdoc />
        /// <remarks>Uses the stable FNV-1a hash, so the value is identical in every process (DET-07).</remarks>
        public override int GetHashCode() => StableHash();

        /// <summary>Hash from the code only, identical in every process.</summary>
        internal int StableHash() => IsNone ? 0 : unchecked((int)Hashing.Fnv1a.Hash32(Code.AsSpan()));

        /// <inheritdoc />
        public override string ToString() => IsNone ? "None" : Code + ": " + Message;
    }
}
