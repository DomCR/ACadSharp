using System;
using System.Collections.Generic;

namespace ACadSharp.IO.DWG.FileHeaders;

internal class DwgSectionDescriptor
{
	/// <remarks>
	/// Is only used for the version <see cref="ACadVersion.AC1018"/> and <see cref="ACadVersion.AC1024"/> or above.
	/// </remarks>
	public int CompressedCode
	{
		get => this._compressed;
		set => this._compressed = value == 1 || value == 2 ? value :
				throw new Exception();
	}

	public ulong CompressedSize { get; set; }

	public ulong DecompressedSize { get; set; } = 0x7400;

	public ulong? Encoding { get; set; }

	public int Encrypted { get; set; }

	public ulong? HashCode { get; set; }

	/// <remarks>
	/// Is only used for the version <see cref="ACadVersion.AC1018"/> and <see cref="ACadVersion.AC1024"/> or above.
	/// </remarks>
	public bool IsCompressed
	{
		get { return this._compressed == 2; }
		set
		{
			this._compressed = value ? 2 : 1;
		}
	}

	public List<DwgLocalSectionMap> LocalSections { get; set; } = new List<DwgLocalSectionMap>();

	public string Name { get; set; } = string.Empty;

	public int PageCount { get; set; }

	public long PageType { get; } = 0x4163043B;

	public int SectionId { get; set; }

	private int _compressed = 2;

	public DwgSectionDescriptor()
	{ }

	public DwgSectionDescriptor(string name)
	{
		this.Name = name;
		switch (this.Name)
		{
			case "":
				this.SectionId = 0;
				break;
			case DwgSectionDefinition.Header:
				this.SectionId = 1;
				break;
			case DwgSectionDefinition.AuxHeader:
				this.SectionId = 2;
				break;
			case DwgSectionDefinition.Classes:
				this.SectionId = 3;
				break;
			case DwgSectionDefinition.Handles:
				this.SectionId = 4;
				break;
			case DwgSectionDefinition.Template:
				this.SectionId = 5;
				break;
			case DwgSectionDefinition.ObjFreeSpace:
				this.SectionId = 6;
				break;
			case DwgSectionDefinition.AcDbObjects:
				this.SectionId = 7;
				break;
			case DwgSectionDefinition.RevHistory:
				this.SectionId = 8;
				break;
			case DwgSectionDefinition.SummaryInfo:
				this.SectionId = 9;
				break;
			case DwgSectionDefinition.Preview:
				this.SectionId = 10;
				break;
			case DwgSectionDefinition.AppInfo:
				this.SectionId = 11;
				break;
			case DwgSectionDefinition.FileDepList:
				this.SectionId = 12;
				break;
			case DwgSectionDefinition.AcDsPrototype:
				this.SectionId = 13;
				break;
			default:
				throw new NotImplementedException($"The section {this.Name} is not implemented.");
		}
	}
}