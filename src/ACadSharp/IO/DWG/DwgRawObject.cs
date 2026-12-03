using System;
using System.Collections.Generic;

namespace ACadSharp.IO.DWG
{
	/// <summary>
	/// The data of an object as it was stored in a DWG file, kept for an object of a type
	/// the library does not read, so that a DWG file of the same version can carry it unchanged.
	/// </summary>
	public sealed class DwgRawObject
	{
		/// <summary>
		/// Version of the file the object was read from; the data is written back only to a file of this version.
		/// </summary>
		public ACadVersion Version { get; }

		/// <summary>
		/// Object type the data starts with: the class number for a class defined in the file.
		/// </summary>
		public short ObjectType { get; }

		/// <summary>
		/// Handle of the owner, as stored in the object.
		/// </summary>
		public ulong OwnerHandle { get; }

		/// <summary>
		/// Every handle the object refers to, in the order stored: the owner, the reactors,
		/// the extension dictionary and then the handles of its own data.
		/// </summary>
		public IReadOnlyList<ulong> Handles { get; }

		/// <summary>
		/// Size of the data in bytes.
		/// </summary>
		public int Size => this._data.Length;

		/// <summary>
		/// R2010+: size in bits of the handle stream at the end of the data, padding included.
		/// </summary>
		internal ulong HandleStreamSize { get; }

		internal byte[] Data => this._data;

		private readonly byte[] _data;

		internal DwgRawObject(ACadVersion version, short objectType, ulong ownerHandle, IReadOnlyList<ulong> handles, byte[] data, ulong handleStreamSize)
		{
			this.Version = version;
			this.ObjectType = objectType;
			this.OwnerHandle = ownerHandle;
			this.Handles = handles;
			this._data = data;
			this.HandleStreamSize = handleStreamSize;
		}

		/// <summary>
		/// A copy of the object's data: the bits from its type to the end of its handle stream,
		/// without the size before it and the CRC after it.
		/// </summary>
		public byte[] GetData()
		{
			return (byte[])this._data.Clone();
		}
	}
}
