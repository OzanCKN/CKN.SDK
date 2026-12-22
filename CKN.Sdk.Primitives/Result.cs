using System;
using System.Collections.Generic;

namespace CKN.Sdk.Primitives
{
    /// <summary>
    /// The outcome of an operation that returns no value: success, or failure with an <see cref="Primitives.Error"/>.
    /// </summary>
    /// <remarks>
    /// Results are used where failure is an expected outcome (parsing untrusted input, validating a command) and an
    /// exception would be the wrong tool: exceptions are slow, easy to forget and, in a lockstep simulation, a thrown
    /// exception on one machine and not another is a desync.
    /// </remarks>
    public readonly struct Result : IEquatable<Result>
    {
        private Result(Error error)
        {
            Error = error;
        }

        /// <summary>The error, or <see cref="Error.None"/> on success.</summary>
        public Error Error { get; }

        /// <summary><see langword="true"/> when the operation succeeded.</summary>
        public bool IsSuccess => Error.IsNone;

        /// <summary><see langword="true"/> when the operation failed.</summary>
        public bool IsFailure => !Error.IsNone;

        /// <summary>Creates a successful result.</summary>
        public static Result Success() => default;

        /// <summary>Creates a failed result.</summary>
        /// <exception cref="ArgumentException"><paramref name="error"/> is <see cref="Error.None"/>.</exception>
        public static Result Failure(Error error)
        {
            if (error.IsNone)
            {
                throw new ArgumentException("A failed result needs an error.", nameof(error));
            }

            return new Result(error);
        }

        /// <summary>Creates a successful result that carries <paramref name="value"/>.</summary>
        public static Result<T> Success<T>(T value) => new Result<T>(value, Error.None);

        /// <summary>Creates a failed result of type <typeparamref name="T"/>.</summary>
        /// <exception cref="ArgumentException"><paramref name="error"/> is <see cref="Error.None"/>.</exception>
        public static Result<T> Failure<T>(Error error)
        {
            if (error.IsNone)
            {
                throw new ArgumentException("A failed result needs an error.", nameof(error));
            }

            return new Result<T>(default!, error);
        }

        /// <summary>Compares two results by their error.</summary>
        public static bool operator ==(Result left, Result right) => left.Equals(right);

        /// <summary>Compares two results by their error.</summary>
        public static bool operator !=(Result left, Result right) => !left.Equals(right);

        /// <inheritdoc />
        public bool Equals(Result other) => Error.Equals(other.Error);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Result other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Error.StableHash();

        /// <inheritdoc />
        public override string ToString() => IsSuccess ? "Success" : "Failure(" + Error + ")";
    }

    /// <summary>
    /// The outcome of an operation that returns a value: success with a <see cref="Value"/>, or failure with an
    /// <see cref="Primitives.Error"/>. Create instances with <see cref="Result.Success{T}(T)"/> and
    /// <see cref="Result.Failure{T}(Error)"/>.
    /// </summary>
    /// <typeparam name="T">Type of the value.</typeparam>
    public readonly struct Result<T> : IEquatable<Result<T>>
    {
        private readonly T _value;

        internal Result(T value, Error error)
        {
            _value = value;
            Error = error;
        }

        /// <summary>The error, or <see cref="Error.None"/> on success.</summary>
        public Error Error { get; }

        /// <summary><see langword="true"/> when the operation succeeded.</summary>
        public bool IsSuccess => Error.IsNone;

        /// <summary><see langword="true"/> when the operation failed.</summary>
        public bool IsFailure => !Error.IsNone;

        /// <summary>The value of a successful result.</summary>
        /// <exception cref="InvalidOperationException">The result is a failure.</exception>
        public T Value
        {
            get
            {
                if (!IsSuccess)
                {
                    throw new InvalidOperationException("The result is a failure and has no value: " + Error);
                }

                return _value;
            }
        }

        /// <summary>Compares two results by error and value.</summary>
        public static bool operator ==(Result<T> left, Result<T> right) => left.Equals(right);

        /// <summary>Compares two results by error and value.</summary>
        public static bool operator !=(Result<T> left, Result<T> right) => !left.Equals(right);

        /// <summary>Gets the value without throwing.</summary>
        /// <param name="value">The value on success; otherwise the default of <typeparamref name="T"/>.</param>
        /// <returns><see langword="true"/> on success.</returns>
        public bool TryGetValue(out T value)
        {
            value = _value;
            return IsSuccess;
        }

        /// <summary>Returns the value on success, otherwise <paramref name="fallback"/>.</summary>
        public T GetValueOrDefault(T fallback) => IsSuccess ? _value : fallback;

        /// <summary>Transforms the value of a successful result; a failure is passed through unchanged.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
        public Result<TOut> Map<TOut>(Func<T, TOut> map)
        {
            Guard.NotNull(map, nameof(map));
            return IsSuccess ? new Result<TOut>(map(_value), Error.None) : new Result<TOut>(default!, Error);
        }

        /// <summary>Chains an operation that can fail; a failure is passed through unchanged.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="bind"/> is null.</exception>
        public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> bind)
        {
            Guard.NotNull(bind, nameof(bind));
            return IsSuccess ? bind(_value) : new Result<TOut>(default!, Error);
        }

        /// <summary>Drops the value and keeps only success or failure.</summary>
        public Result ToResult() => IsSuccess ? Result.Success() : Result.Failure(Error);

        /// <inheritdoc />
        public bool Equals(Result<T> other) =>
            Error.Equals(other.Error) && (!IsSuccess || EqualityComparer<T>.Default.Equals(_value, other._value));

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Result<T> other && Equals(other);

        /// <inheritdoc />
        /// <remarks>Only the error contributes, so the hash is stable across processes for every <typeparamref name="T"/>.</remarks>
        public override int GetHashCode() => Error.StableHash();

        /// <inheritdoc />
        public override string ToString() => IsSuccess ? "Success(" + _value + ")" : "Failure(" + Error + ")";
    }
}
