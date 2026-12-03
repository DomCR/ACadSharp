using ACadSharp.Classes;
using ACadSharp.Objects;
using CSUtilities.Converters;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp.IO.DWG;

/// <summary>
/// Objects of a type the library does not read, written back with the data they were read with.
/// </summary>
internal partial class DwgObjectWriter
{
	private Dictionary<ulong, ulong> _rawSuns;

	/// <summary>
	/// Whether an object can be written as it was read: it was read from a DWG file of the version written,
	/// its class keeps the number its data starts with, and its owner is in the document,
	/// or, for <paramref name="ownerInDocument"/> false, already written.
	/// </summary>
	private bool isRawWritable(UnknownNonGraphicalObject obj, bool ownerInDocument)
	{
		DwgRawObject raw = obj.RawData;
		if (raw == null || raw.Version != this._version || obj.Document != this._document)
		{
			return false;
		}

		if (obj.DxfClass != null
			&& (!this._document.Classes.TryGetByName(obj.DxfClass.DxfName, out DxfClass dxfClass)
				|| dxfClass.ClassNumber != raw.ObjectType))
		{
			return false;
		}

		if (raw.OwnerHandle == 0)
		{
			return true;
		}

		return ownerInDocument
			? this._document.TryGetCadObject(raw.OwnerHandle, out CadObject _)
			: this.Map.ContainsKey(raw.OwnerHandle);
	}

	/// <summary>
	/// Handle of the sun an owner holds, if the sun is written as it was read; otherwise 0.
	/// </summary>
	private ulong rawSunHandle(CadObject owner)
	{
		if (this._rawSuns == null)
		{
			this._rawSuns = new Dictionary<ulong, ulong>();
			foreach (UnknownNonGraphicalObject obj in this._document.GetCadObjects<UnknownNonGraphicalObject>())
			{
				if (obj.DxfClass?.DxfName == DxfFileToken.EntitySun
					&& this.isRawWritable(obj, true)
					&& obj.RawData.OwnerHandle != 0)
				{
					this._rawSuns[obj.RawData.OwnerHandle] = obj.Handle;
				}
			}
		}

		return owner != null && this._rawSuns.TryGetValue(owner.Handle, out ulong handle) ? handle : 0;
	}

	private void writeRawObject(UnknownNonGraphicalObject obj)
	{
		if (this.Map.ContainsKey(obj.Handle))
		{
			return;
		}

		DwgRawObject raw = obj.RawData;

		long position = this._stream.Position;
		CRC8StreamHandler crc = new CRC8StreamHandler(this._stream, 0xC0C1);

		//MS : Size of object, not including the CRC
		this.writeSize(crc, (uint)raw.Size);

		//R2010+:
		if (this.R2010Plus)
		{
			//MC : Size in bits of the handle stream
			this.writeSizeInBits(crc, raw.HandleStreamSize);
		}

		crc.Write(raw.Data, 0, raw.Size);
		this._stream.Write(LittleEndianConverter.Instance.GetBytes(crc.Seed), 0, 2);

		this.Map.Add(obj.Handle, position);

		if (obj.XDictionary != null)
		{
			this.enqueueValidObject(obj.XDictionary);
		}
	}

	/// <summary>
	/// Write the objects kept as read that no dictionary holds, once their owner is written.
	/// </summary>
	private void writeRawObjects()
	{
		List<UnknownNonGraphicalObject> pending = this._document.GetCadObjects<UnknownNonGraphicalObject>()
			.Where(o => o.RawData != null && !this.Map.ContainsKey(o.Handle))
			.OrderBy(o => o.Handle)
			.ToList();

		bool written = true;
		while (written && pending.Count > 0)
		{
			written = false;
			foreach (UnknownNonGraphicalObject obj in pending.ToArray())
			{
				if (!this.isRawWritable(obj, false))
				{
					continue;
				}

				this.writeRawObject(obj);
				pending.Remove(obj);
				written = true;
			}

			this.writeObjects();
		}
	}
}
