using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ACadSharp.Entities
{
	/// <summary>
	/// Explicit read state for a <see cref="TchMText"/> carrier.
	/// </summary>
	public sealed class TchMTextReadState
	{
		private static readonly IReadOnlyList<string> s_payloadOnly =
			new ReadOnlyCollection<string>(new[] { "payload" });

		/// <summary>
		/// The class was retained, but none of its private payload was decoded.
		/// </summary>
		public static TchMTextReadState Unsupported { get; } =
			new TchMTextReadState(TchTextSupportStatus.Unsupported, s_payloadOnly);

		/// <summary>
		/// The raw native UTF-16 text stream was decoded. All other private
		/// TCH_MTEXT payload fields remain unsupported.
		/// </summary>
		public static TchMTextReadState RawText { get; } =
			new TchMTextReadState(
				TchTextSupportStatus.Partial,
				new ReadOnlyCollection<string>(new[] { "payload beyond raw native text stream" }));

		/// <summary>
		/// Current semantic decoding status.
		/// </summary>
		public TchTextSupportStatus Status { get; }

		/// <summary>
		/// Scopes whose semantic fields are not available.
		/// </summary>
		public IReadOnlyList<string> UnsupportedScopes { get; }

		private TchMTextReadState(TchTextSupportStatus status, IReadOnlyList<string> unsupportedScopes)
		{
			this.Status = status;
			this.UnsupportedScopes = unsupportedScopes;
		}
	}
}
