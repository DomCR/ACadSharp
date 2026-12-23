using ACadSharp.Classes;
using CSMath;
using System;

namespace ACadSharp.Entities
{
	/// <summary>
	/// Read-only carrier for an opt-in native TCH_TEXT entity.
	/// </summary>
	/// <remarks>
	/// The verified text value, height and rotation are decoded from the AC1032
	/// TDbText payload. Other private fields remain opaque, and the entity is
	/// not writable by the DWG or DXF writers.
	/// </remarks>
	public sealed class TchText : Entity
	{
		internal const string TchDxfName = "TCH_TEXT";
		internal const string TchCppClassName = "TDbText";

		private byte[] _rawPayloadSnapshot = Array.Empty<byte>();
		private string _value;
		private double? _height;
		private double? _rotation;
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
		public TchTextReadState ReadState { get; internal set; }

		/// <summary>
		/// Native TCH text content, or null if the payload was not decoded.
		/// </summary>
		public string Value => this._value;

		/// <summary>
		/// Native text height in drawing units, or null if unavailable.
		/// </summary>
		public double? Height => this._height;

		/// <summary>
		/// Native text rotation in radians, or null if unavailable. This follows
		/// the unit convention used by <see cref="TextEntity.Rotation"/>.
		/// </summary>
		public double? Rotation => this._rotation;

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

		internal TchText(DxfClass dxfClass)
		{
			if (dxfClass == null)
			{
				throw new ArgumentNullException(nameof(dxfClass));
			}

			this.DxfClass = dxfClass;
			this.ReadState = TchTextReadState.Unsupported;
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

		internal void SetDecodedText(string value, double height, double rotationRadians)
		{
			this._value = value;
			this._height = height;
			this._rotation = rotationRadians;
			this.ReadState = TchTextReadState.TextHeightRotation;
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
