using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ACadSharp.Entities
{
	/// <summary>
	/// Availability of semantic decoding for a read-only TCH text carrier.
	/// </summary>
	public enum TchTextSupportStatus
	{
		/// <summary>
		/// The object is retained, but its private TCH payload is not decoded.
		/// </summary>
		Unsupported,

		/// <summary>
		/// Some, but not all, private TCH payload fields were decoded.
		/// </summary>
		Partial,

		/// <summary>
		/// The decoded scope is complete for the supported class and version.
		/// </summary>
		Complete,
	}

	/// <summary>
	/// Explicit read state for a <see cref="TchText"/> carrier.
	/// </summary>
	public sealed class TchTextReadState
	{
		private static readonly IReadOnlyList<string> s_payloadOnly =
			new ReadOnlyCollection<string>(new[] { "payload" });

		/// <summary>
		/// The class was retained, but none of its private payload was decoded.
		/// </summary>
		public static TchTextReadState Unsupported { get; } =
			new TchTextReadState(TchTextSupportStatus.Unsupported, s_payloadOnly);

		/// <summary>
		/// Native text value, height and rotation were decoded. Other private
		/// TCH payload fields remain unsupported.
		/// </summary>
		public static TchTextReadState TextHeightRotation { get; } =
			new TchTextReadState(
				TchTextSupportStatus.Partial,
				new ReadOnlyCollection<string>(new[] { "payload beyond text, height and rotation" }));

		/// <summary>
		/// Current semantic decoding status.
		/// </summary>
		public TchTextSupportStatus Status { get; }

		/// <summary>
		/// Scopes whose semantic fields are not available.
		/// </summary>
		public IReadOnlyList<string> UnsupportedScopes { get; }

		private TchTextReadState(TchTextSupportStatus status, IReadOnlyList<string> unsupportedScopes)
		{
			this.Status = status;
			this.UnsupportedScopes = unsupportedScopes;
		}
	}
}
