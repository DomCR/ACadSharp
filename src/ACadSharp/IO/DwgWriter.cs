using ACadSharp.Exceptions;
using ACadSharp.IO.DWG;
using ACadSharp.IO.DWG.DwgStreamWriters;
using ACadSharp.IO.DWG.FileHeaders;
using ACadSharp.Tables.Collections;
using CSUtilities.IO;
using CSUtilities.Text;
using System.Collections.Generic;
using System.IO;

namespace ACadSharp.IO;

/// <summary>
/// Class for writing a DWG from a <see cref="CadDocument"/>.
/// </summary>
public class DwgWriter : CadWriterBase<DwgWriterConfiguration>
{
	public DwgPreview Preview { get; set; }

	private ACadVersion _version { get { return this._document.Header.Version; } }

	private DwgFileHeader _fileHeader;

	private IDwgFileHeaderWriter _fileHeaderWriter;

	private Dictionary<ulong, long> _handlesMap = new Dictionary<ulong, long>();

	/// <summary>
	/// Initializes a new instance of the <see cref="DwgWriter"/> class.
	/// </summary>
	/// <param name="filename"></param>
	/// <param name="document"></param>
	public DwgWriter(string filename, CadDocument document)
		: this(File.Create(filename), document)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="DwgWriter"/> class.
	/// </summary>
	/// <param name="stream"></param>
	/// <param name="document"></param>
	public DwgWriter(Stream stream, CadDocument document) : base(stream, document)
	{
		this._fileHeader = DwgFileHeader.CreateFileHeader(this._version);
	}

	/// <summary>
	/// Write a <see cref="CadDocument"/> into a file
	/// </summary>
	/// <param name="filename"></param>
	/// <param name="document"></param>
	/// <param name="configuration"></param>
	/// <param name="notification"></param>
	public static void Write(string filename, CadDocument document, DwgWriterConfiguration configuration = null, NotificationEventHandler notification = null)
	{
		using (DwgWriter writer = new DwgWriter(filename, document))
		{
			if (configuration != null)
			{
				writer.Configuration = configuration;
			}

			writer.OnNotification += notification;
			writer.Write();
		}
	}

	/// <summary>
	/// Write a <see cref="CadDocument"/> intio a <see cref="Stream"/>
	/// </summary>
	/// <param name="stream"></param>
	/// <param name="document"></param>
	/// <param name="notification"></param>
	public static void Write(Stream stream, CadDocument document, DwgWriterConfiguration configuration = null, NotificationEventHandler notification = null)
	{
		using (DwgWriter writer = new DwgWriter(stream, document))
		{
			if (configuration != null)
			{
				writer.Configuration = configuration;
			}

			writer.OnNotification += notification;
			writer.Write();
		}
	}

	/// <inheritdoc/>
	public override void Dispose()
	{
		this._stream.Dispose();
	}

	/// <inheritdoc/>
	public override void Write()
	{
		base.Write();

		if (this._version < ACadVersion.AC1018)
		{
			this._document.VEntityControl ??= new ViewportEntityControl(this._document);
		}

		if (this._version <= ACadVersion.AC1014)
		{
			this.addR14Classes();
		}

		this.getFileHeaderWriter();

		this.writeHeader();
		this.writeClasses();
		//this.writeEmptySection();
		this.writeSummaryInfo();
		this.writePreview();
		//this.writeVBASection();
		this.writeAppInfo();
		this.writeFileDepList();
		this.writeRevHistory();
		//this.writeSecurity();
		this.writeAuxHeader();
		this.writeObjects();
		this.writeObjFreeSpace();
		this.writeTemplate();
		this.writePrototype();

		//Write in the last place to avoid conflicts with versions < AC1018
		this.writeHandles();

		this._fileHeaderWriter.WriteFile();

		this._stream.Flush();

		if (this.Configuration.CloseStream)
		{
			this._stream.Close();
		}
	}

	private void getFileHeaderWriter()
	{
		switch (this._document.Header.Version)
		{
			case ACadVersion.MC0_0:
			case ACadVersion.AC1_2:
			case ACadVersion.AC1_4:
			case ACadVersion.AC1_50:
			case ACadVersion.AC2_10:
			case ACadVersion.AC1002:
			case ACadVersion.AC1003:
			case ACadVersion.AC1004:
			case ACadVersion.AC1006:
			case ACadVersion.AC1009:
				throw new CadNotSupportedException(this._document.Header.Version);
			//R13 and R14 share the R2000 file layout
			case ACadVersion.AC1012:
			case ACadVersion.AC1014:
			case ACadVersion.AC1015:
				this._fileHeaderWriter = new DwgFileHeaderWriterAC15(this._stream, this._encoding, this._document);
				break;
			case ACadVersion.AC1018:
				this._fileHeaderWriter = new DwgFileHeaderWriterAC18(this._stream, this._encoding, this._document);
				break;
			case ACadVersion.AC1021:
				this._fileHeaderWriter = new DwgFileHeaderWriterAC21(this._stream, this._encoding, this._document);
				break;
			case ACadVersion.AC1024:
			case ACadVersion.AC1027:
			case ACadVersion.AC1032:
				this._fileHeaderWriter = new DwgFileHeaderWriterAC18(this._stream, this._encoding, this._document);
				break;
			case ACadVersion.Unknown:
			default:
				throw new CadNotSupportedException();
		}
	}

	private void writeAppInfo()
	{
		if (this._fileHeader.AcadVersion < ACadVersion.AC1018)
			return;

		MemoryStream stream = new MemoryStream();
		DwgAppInfoWriter writer = new DwgAppInfoWriter(this._version, stream);
		writer.Write();

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.AppInfo, stream, false, 0x80);
	}

	private void writeAuxHeader()
	{
		MemoryStream stream = new MemoryStream();
		DwgAuxHeaderWriter writer = new DwgAuxHeaderWriter(stream, this._encoding, this._document.Header);
		writer.Write();

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.AuxHeader, stream, true);
	}

	/// <summary>
	/// R13 – R14 keep lightweight polylines, hatches, xrecords and placeholders as classes: the fixed object numbers
	/// came with AutoCAD 2000. Adds the classes the drawing does not have yet.
	/// </summary>
	private void addR14Classes()
	{
		void add(string dxfName, string cppName, bool entity)
		{
			if (this._document.Classes.Contains(dxfName))
			{
				return;
			}

			this._document.Classes.Add(new ACadSharp.Classes.DxfClass
			{
				DxfName = dxfName,
				CppClassName = cppName,
				ApplicationName = "ObjectDBX Classes",
				ClassNumber = (short)(500 + this._document.Classes.Count),
				IsAnEntity = entity,
				ProxyFlags = ACadSharp.Classes.ProxyFlags.None,
				InstanceCount = this._document.GetInstanceCount(dxfName),
			});
		}

		add(DxfFileToken.EntityLwPolyline, "AcDbPolyline", true);
		add(DxfFileToken.EntityHatch, "AcDbHatch", true);
		add(DxfFileToken.ObjectXRecord, "AcDbXrecord", false);
		add(DxfFileToken.ObjectPlaceholder, "AcDbPlaceHolder", false);
	}

	private void writeClasses()
	{
		MemoryStream stream = new MemoryStream();
		DwgClassesWriter writer = new DwgClassesWriter(stream, this._document, this._encoding);
		writer.Write();

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.Classes, stream, true);
	}

	private void writeFileDepList()
	{
		//ACadVersion.AC1021 should have this section but right now it breaks the files
		if (this._fileHeader.AcadVersion < ACadVersion.AC1018 || this._fileHeader.AcadVersion == ACadVersion.AC1021)
			return;

		MemoryStream stream = new MemoryStream();
		StreamIO swriter = new StreamIO(stream);

		//nt32	4	Feature count(ftc)
		swriter.Write<uint>(0);

		//String32	ftc * (4 + n)	Feature name list.A feature name is one of the following:
		/*
		 * “Acad: XRef” (for block table record)
		 * “Acad: Image” (for image definition)
		 * “Acad: PlotConfig” (for plotsetting)
		 * “Acad: Text” (for text style)
		*/

		//Int32	4	File count
		swriter.Write<uint>(0);

		//Then follows an array of features(repeated file count times). The feature name + the full filename constitute the lookup key of a file dependency:

		//String32	4 + n	Full filename
		//String32	4 + n	Found path, path at which file was found
		//String32	4 + n	Fingerprint GUID(applies to xref’s only)
		//String32	4 + n	Version GUID(applies to xref’s only)
		//Int32	4	Feature index in the feature list above.
		//Int32	4	Timestamp(Seconds since 1 / 1 / 1980)
		//Int32	4	Filesize
		//Int16	2	Affects graphics(1 = true, 0 = false)
		//Int32	4	Reference count

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.FileDepList, stream, false, 0x80);
	}

	private void writeHandles()
	{
		MemoryStream stream = new MemoryStream();
		DwgHandleWriter writer = new DwgHandleWriter(this._version, stream, this._handlesMap);
		writer.Write(this._fileHeaderWriter.HandleSectionOffset);

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.Handles, stream, true);
	}

	private void writeHeader()
	{
		MemoryStream stream = new MemoryStream();
		DWG.DwgHeaderWriter writer = new DWG.DwgHeaderWriter(stream, this._document, this._encoding);
		writer.OnNotification += this.triggerNotification;
		writer.Write();

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.Header, stream, true);
	}

	private void writeObjects()
	{
		MemoryStream stream = new MemoryStream();
		DwgObjectWriter writer = new DwgObjectWriter(
			stream,
			this._document,
			this._encoding,
			this.Configuration.WriteXRecords,
			this.Configuration.WriteXData,
			this.Configuration.WriteShapes,
			this.Configuration.WriteDynamicBlockData);
		writer.OnNotification += this.triggerNotification;
		writer.Write();

		this._handlesMap = writer.Map;

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.AcDbObjects, stream, true);
	}

	private void writeObjFreeSpace()
	{
		MemoryStream stream = new MemoryStream();
		StreamIO writer = new StreamIO(stream);

		//Int32	4	0
		writer.Write<int>(0);
		//UInt32	4	Approximate number of objects in the drawing(number of handles).
		writer.Write<uint>((uint)this._handlesMap.Count);

		//Julian datetime	8	If version > R14 then system variable TDUPDATE otherwise TDUUPDATE.
		if (this._version >= ACadVersion.AC1015)
		{
			CadUtils.DateToJulian(this._document.Header.UniversalUpdateDateTime, out int jdate, out int mili);
			writer.Write<int>(jdate);
			writer.Write<int>(mili);
		}
		else
		{
			CadUtils.DateToJulian(this._document.Header.UpdateDateTime, out int jdate, out int mili);
			writer.Write<int>(jdate);
			writer.Write<int>(mili);
		}

		//UInt32	4	Offset of the objects section in the stream.
		writer.Write<uint>(0);  //It may be the cause of failure for version AC1024

		//UInt8	1	Number of 64 - bit values that follow(ODA writes 4).
		writer.Stream.WriteByte(4);
		//UInt32	4	ODA writes 0x00000032
		writer.Write<uint>(0x00000032);
		//UInt32	4	ODA writes 0x00000000
		writer.Write<uint>(0x00000000);
		//UInt32	4	ODA writes 0x00000064
		writer.Write<uint>(0x00000064);
		//UInt32	4	ODA writes 0x00000000
		writer.Write<uint>(0x00000000);
		//UInt32	4	ODA writes 0x00000200
		writer.Write<uint>(0x00000200);
		//UInt32	4	ODA writes 0x00000000
		writer.Write<uint>(0x00000000);
		//UInt32	4	ODA writes 0xffffffff
		writer.Write<uint>(0xffffffff);
		//UInt32	4	ODA writes 0x00000000
		writer.Write<uint>(0x00000000);

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.ObjFreeSpace, stream, true);
	}

	private void writePreview()
	{
		MemoryStream stream = new MemoryStream();
		DwgPreviewWriter writer = new DwgPreviewWriter(this._version, stream);

		if (this.Preview != null && this.Preview.Code != DwgPreview.PreviewType.Unknown)
		{
			writer.Write(this.Preview, this._stream.Position);

			//Page has to fit the image byte size, in intervals of 0x400
			int pageSize = (int)((stream.Length % 0x400) * 0x400 + 0x400);
			this._fileHeaderWriter.AddSection(DwgSectionDefinition.Preview, stream, false, pageSize);
		}
		else
		{
			writer.Write();
			this._fileHeaderWriter.AddSection(DwgSectionDefinition.Preview, stream, false, 0x400);
		}
	}

	private void writePrototype()
	{
		if (this._version < ACadVersion.AC1027 || !this.Configuration.WriteACISData)
		{
			return;
		}

		var dataStorage = this._document.CreateDataStorage();
		if (dataStorage == null)
		{
			return;
		}

		MemoryStream stream = new MemoryStream();
		DwgPrototype1bWriter writer = new DwgPrototype1bWriter(this._version, stream, this._encoding, dataStorage);
		writer.OnNotification += this.triggerNotification;
		writer.Write();

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.AcDsPrototype, stream, true);
	}

	private void writeRevHistory()
	{
		if (this._fileHeader.AcadVersion < ACadVersion.AC1018)
			return;

		MemoryStream stream = new MemoryStream();
		StreamIO swriter = new StreamIO(stream);
		swriter.Write<uint>(0);
		swriter.Write<uint>(0);
		swriter.Write<uint>(1);
		swriter.Write<uint>(0);
		this._fileHeaderWriter.AddSection(DwgSectionDefinition.RevHistory, stream, true);
	}

	private void writeSummaryInfo()
	{
		///<see cref="DwgReader.ReadSummaryInfo"/>

		if (this._fileHeader.AcadVersion < ACadVersion.AC1018)
			return;

		MemoryStream stream = new MemoryStream();
		var writer = DwgStreamWriterBase.GetStreamWriter(this._version, stream, TextEncoding.Windows1252());

		CadSummaryInfo info = this._document.SummaryInfo;

		writer.WriteTextUnicode(info.Title);
		writer.WriteTextUnicode(info.Subject);
		writer.WriteTextUnicode(info.Author);
		writer.WriteTextUnicode(info.Keywords);
		writer.WriteTextUnicode(info.Comments);
		writer.WriteTextUnicode(info.LastSavedBy);
		writer.WriteTextUnicode(info.RevisionNumber);
		writer.WriteTextUnicode(info.HyperlinkBase);

		//?	8	Total editing time(ODA writes two zero Int32’s)
		writer.WriteInt(0);
		writer.WriteInt(0);

		writer.Write8BitJulianDate(info.CreatedDate);
		writer.Write8BitJulianDate(info.ModifiedDate);

		//Int16	2 + 2 * (2 + n)	Property count, followed by PropertyCount key/value string pairs.
		writer.WriteRawShort((ushort)info.Properties.Count);
		foreach (KeyValuePair<string, string> property in info.Properties)
		{
			writer.WriteTextUnicode(property.Key);
			writer.WriteTextUnicode(property.Value);
		}

		writer.WriteInt(0);
		writer.WriteInt(0);

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.SummaryInfo, stream, false, 0x100);
	}

	private void writeTemplate()
	{
		MemoryStream stream = new MemoryStream();
		StreamIO writer = new StreamIO(stream);

		//Int16	2	Template description string length in bytes(the ODA always writes 0 here).
		writer.Write<short>(0);
		//UInt16	2	MEASUREMENT system variable(0 = English, 1 = Metric).
		writer.Write<ushort>((ushort)this._document.Header.MeasurementUnits);

		this._fileHeaderWriter.AddSection(DwgSectionDefinition.Template, stream, true);
	}
}