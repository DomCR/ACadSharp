using ACadSharp.Classes;
using CSMath;
using System;

namespace ACadSharp.Entities
{
	/// <summary>
	/// Read-only carrier for an opt-in native TCH_MTEXT entity.
	/// </summary>
	/// <remarks>
	/// Only the verified raw UTF-16 text stream is exposed. Its line separators
	/// are preserved as stored and are not claimed to be DXF MTEXT formatting.
	/// All other private fields remain opaque, and the entity is not writable by
	/// the DWG or DXF writers.
	/// </remarks>
	public sealed class TchMText : Entity
	{
		internal const string TchDxfName = "TCH_MTEXT";
		internal const string TchCppClassName = "TDbMText";

		private byte[] _rawPayloadSnapshot = Array.Empty<byte>();
		private string _value;
		private ulong? _ownerHandle;

		/// <inheritdoc/>
		public override ObjectType ObjectType => ObjectType.UNDEFINED;

		/// <inheritdoc/>
		public override string ObjectName => this.DxfClass?.DxfName ?? TchDxfName;

		/// <inheritdoc/>
		public override string SubclassMarker => this.DxfClass?.CppClassName ?? DxfSubclassMarker.Entity;

		/// <summary>
		/// Original class definition that matched this carrier.
		/// </summary>
		public DxfClass DxfClass { get; }

		/// <summary>
		/// Explicit statement of which scopes are decoded and which remain unsupported.
		/// </summary>
		public TchMTextReadState ReadState { get; internal set; }

		/// <summary>
		/// Raw native text stream, or null if the payload was not decoded. Any
		/// embedded or trailing line separators are preserved exactly.
		/// </summary>
		public string Value => this._value;

		/// <summary>
		/// Owner handle retained from the entity's common data when available.
		/// </summary>
		public ulong? OwnerHandle => this.Owner?.Handle ?? this._ownerHandle;

		/// <summary>
		/// Whether opaque payload bytes were retained for this carrier.
		/// </summary>
		public bool HasRawPayloadSnapshot => this._rawPayloadSnapshot.Length > 0;

		/// <summary>
		/// Number of opaque payload bytes retained before the handle section.
		/// </summary>
		public int RawPayloadLength => this._rawPayloadSnapshot.Length;

		internal ReadOnlyMemory<byte> RawPayloadSnapshot => this._rawPayloadSnapshot;

		internal long RawPayloadBitLength { get; private set; }

		internal TchMText(DxfClass dxfClass)
		{
			if (dxfClass == null)
			{
				throw new ArgumentNullException(nameof(dxfClass));
			}

			this.DxfClass = dxfClass;
			this.ReadState = TchMTextReadState.Unsupported;
		}

		internal static bool IsSupportedClassDefinition(ACadVersion version, DxfClass dxfClass)
		{
			return version == ACadVersion.AC1032
				&& dxfClass != null
				&& dxfClass.IsAnEntity
				&& dxfClass.DxfName == TchDxfName
				&& dxfClass.CppClassName == TchCppClassName;
		}

		internal void SetOwnerHandle(ulong? ownerHandle)
		{
			this._ownerHandle = ownerHandle;
		}

		internal void SetRawPayloadSnapshot(byte[] rawPayload)
		{
			this._rawPayloadSnapshot = rawPayload ?? Array.Empty<byte>();
		}

		internal void SetRawPayloadBitLength(long bitLength)
		{
			this.RawPayloadBitLength = bitLength;
		}

		internal void SetDecodedText(string value)
		{
			this._value = value;
			this.ReadState = TchMTextReadState.RawText;
		}

		/// <inheritdoc/>
		public override void ApplyTransform(Transform transform)
		{
		}

		/// <inheritdoc/>
		public override BoundingBox GetBoundingBox()
		{
			return BoundingBox.Null;
		}
	}
}
