using ACadSharp.DataStorage;
using System;

namespace ACadSharp.IO.DXF.DxfStreamWriter;

/// <summary>
/// ACDSDATA section of AutoCAD 2013+ DXF: the ACIS / ASM data of 3D solids, regions and bodies.
/// </summary>
/// <remarks>
/// The layout is the one AutoCAD writes: the thumbnail and ASM data schemas with their embedded attribute
/// records, the four attribute schemas, then one record per solid with its handle and binary data in chunks of at most
/// 127 bytes. Only binary (SAB / ASM) data can be stored here; SAT text is left out.
/// </remarks>
internal class DxfAcdsDataSectionWriter : DxfSectionWriterBase
{
	public override string SectionName { get { return DxfFileToken.AcdsDataSection; } }

	private const int asmSchemaIndex = 1;

	private const int maxChunkLength = 127;

	private CadFileDataStorage _dataStorage;

	public DxfAcdsDataSectionWriter(CadFileDataStorage dataStorage, IDxfStreamWriter writer, CadDocument document, CadObjectHolder objectHolder, DxfWriterConfiguration configuration)
		: base(writer, document, objectHolder, configuration)
	{
		this._dataStorage = dataStorage;
	}

	protected override void writeSection()
	{
		this._writer.Write(70, 2);
		this._writer.Write(71, 2);

		this.writeDataSchema(0, CadFileDataStorage.ThumbnailSchema, CadFileDataStorage.ThumbnailData);
		this.writeDataSchema(asmSchemaIndex, CadFileDataStorage.AcDb3DSolid_ASM_Data, CadFileDataStorage.AsmData);
		this.writeAttributeSchema(2, CadFileDataStorage.TreatedAsObjectDataSchemaName, CadFileDataStorage.TreatedAsObjectData, 1);
		this.writeAttributeSchema(3, CadFileDataStorage.LegacySchemaName, CadFileDataStorage.Legacy, 1);
		this.writeAttributeSchema(4, CadFileDataStorage.IndexedPropertySchemaName, CadFileDataStorage.Indexable, 1);
		this.writeAttributeSchema(5, CadFileDataStorage.HandleAttributeSchemaName, CadFileDataStorage.HandleAttribute, 7);

		foreach (AcdsRecord record in this._dataStorage.Records)
		{
			this.writeAcdsRecord(record);
		}
	}

	private void writeAcdsRecord(AcdsRecord record)
	{
		if (!record.Columns.TryGetValue(CadFileDataStorage.AcDbDsId, out AcdsRecordColumn id)
			|| !record.Columns.TryGetValue(CadFileDataStorage.AsmData, out AcdsRecordColumn data)
			|| data.Data == null)
		{
			return;
		}

		byte[] bytes = data.Data.ToArray();
		if (!AcisEncryption.IsBinary(bytes))
		{
			this.notify($"ACIS data of {id.Handle:X} is SAT text and is not written to the ACDSDATA section.", NotificationType.Warning);
			return;
		}

		this._writer.Write(0, DxfFileToken.AcdsRecord);
		this._writer.Write(90, asmSchemaIndex);
		this._writer.Write(2, CadFileDataStorage.AcDbDsId);
		this._writer.Write(280, (byte)10);
		this._writer.Write(320, id.Handle);
		this._writer.Write(2, CadFileDataStorage.AsmData);
		this._writer.Write(280, (byte)15);
		this._writer.Write(94, bytes.Length);

		for (int start = 0; start < bytes.Length; start += maxChunkLength)
		{
			byte[] chunk = new byte[Math.Min(maxChunkLength, bytes.Length - start)];
			Array.Copy(bytes, start, chunk, 0, chunk.Length);
			this._writer.Write(310, chunk);
		}
	}

	/// <summary>
	/// Schema with an id and a data property (thumbnail, ASM data) and its embedded attribute records.
	/// </summary>
	private void writeDataSchema(int index, string name, string dataName)
	{
		this._writer.Write(0, DxfFileToken.AcdsSchema);
		this._writer.Write(90, index);
		this._writer.Write(1, name);
		this._writer.Write(2, CadFileDataStorage.AcDbDsId);
		this._writer.Write(280, (byte)10);
		this._writer.Write(91, 8);
		this._writer.Write(2, dataName);
		this._writer.Write(280, (byte)15);
		this._writer.Write(91, 0);

		this.writeEmbeddedRecord(95, index, 2, CadFileDataStorage.TreatedAsObjectData, 1);
		this.writeEmbeddedRecord(95, index, 3, CadFileDataStorage.Legacy, 1);
		this.writeEmbeddedRecord(1, CadFileDataStorage.AcDbDsId, 4, CadFileDataStorage.Indexable, 1);
		this.writeEmbeddedRecord(1, CadFileDataStorage.AcDbDsId, 5, CadFileDataStorage.HandleAttribute, 7);
	}

	private void writeEmbeddedRecord(int code, object target, int schema, string attribute, byte type)
	{
		this._writer.Write(101, DxfFileToken.AcdsRecord);
		this._writer.Write(code, target);
		this._writer.Write(90, schema);
		this._writer.Write(2, attribute);
		this._writer.Write(280, type);
		if (type == 7)
		{
			this._writer.Write(282, (byte)1);
		}
		else
		{
			this._writer.Write(291, true);
		}
	}

	/// <summary>
	/// Attribute schema: a single attribute property.
	/// </summary>
	private void writeAttributeSchema(int index, string name, string attribute, byte type)
	{
		this._writer.Write(0, DxfFileToken.AcdsSchema);
		this._writer.Write(90, index);
		this._writer.Write(1, name);
		this._writer.Write(2, attribute);
		this._writer.Write(280, type);
		if (type == 7)
		{
			this._writer.Write(91, 1);
			this._writer.Write(284, (byte)1);
		}
		else
		{
			this._writer.Write(91, 0);
		}
	}
}
