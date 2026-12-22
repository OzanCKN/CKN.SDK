using System;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.BuildCodes
{
    /// <summary>Marker, version and size limits of a build code format.</summary>
    public sealed class BuildCodeOptions
    {
        /// <summary>Creates options.</summary>
        /// <param name="markerLetters">Marker letters (1–8 upper-case ASCII letters). Keep them free of any product name.</param>
        /// <param name="version">Format version written after the letters (1–999).</param>
        /// <param name="maxLength">Longest accepted code in characters (16–1,024).</param>
        /// <exception cref="ArgumentException">A value is invalid.</exception>
        public BuildCodeOptions(string markerLetters = "BC", int version = 1, int maxLength = 96)
        {
            Guard.NotNullOrEmpty(markerLetters, nameof(markerLetters));
            if (markerLetters.Length > 8)
            {
                throw new ArgumentException("Marker letters are at most 8 characters.", nameof(markerLetters));
            }

            for (int i = 0; i < markerLetters.Length; i++)
            {
                if (markerLetters[i] < 'A' || markerLetters[i] > 'Z')
                {
                    throw new ArgumentException("Marker letters are upper-case ASCII letters.", nameof(markerLetters));
                }
            }

            MarkerLetters = markerLetters;
            Version = Guard.InRange(version, 1, 999, nameof(version));
            MaxLength = Guard.InRange(maxLength, 16, 1024, nameof(maxLength));
            Marker = markerLetters + version.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int payloadChars = MaxLength - Marker.Length - 1 - BuildCodeCodec.CheckLength - 1;
            if (payloadChars < 2)
            {
                throw new ArgumentException("The maximum length leaves no room for a payload.", nameof(maxLength));
            }

            MaxPayloadBytes = (payloadChars * 5) / 8;
        }

        /// <summary>The default format: <c>BC1-&lt;payload&gt;-&lt;check&gt;</c>, at most 96 characters.</summary>
        public static BuildCodeOptions Default { get; } = new BuildCodeOptions();

        /// <summary>Marker letters.</summary>
        public string MarkerLetters { get; }

        /// <summary>Format version.</summary>
        public int Version { get; }

        /// <summary>Full marker (letters followed by the version), for example <c>BC1</c>.</summary>
        public string Marker { get; }

        /// <summary>Longest accepted code in characters.</summary>
        public int MaxLength { get; }

        /// <summary>Largest payload that fits in <see cref="MaxLength"/>.</summary>
        public int MaxPayloadBytes { get; }
    }
}
