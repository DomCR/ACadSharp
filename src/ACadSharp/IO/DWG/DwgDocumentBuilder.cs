using ACadSharp.Entities;
using ACadSharp.Objects;
using ACadSharp.IO.Templates;
using System.Collections.Generic;

namespace ACadSharp.IO.DWG;

internal class DwgDocumentBuilder : CadDocumentBuilder
{
	public DwgReaderConfiguration Configuration { get; }

	public DwgHeaderHandlesCollection HeaderHandles { get; set; } = new();

	public List<CadBlockRecordTemplate> BlockRecordTemplates { get; set; } = new();

	public List<Entity> PaperSpaceEntities { get; } = new();

	public List<Entity> ModelSpaceEntities { get; } = new();

	public override bool KeepUnknownEntities => this.Configuration.KeepUnknownEntities;

	public override bool KeepUnknownNonGraphicalObjects => this.Configuration.KeepUnknownNonGraphicalObjects;

	public override bool IgnoreProxyGraphics => this.Configuration.IgnoreProxyGraphics;

	public DwgDocumentBuilder(ACadVersion version, CadDocument document, DwgReaderConfiguration configuration)
		: base(version, document)
	{
		this.Configuration = configuration;
	}

	public override void BuildDocument()
	{
		this.createMissingHandles();

		//Set the names for the block records before add them to the table
		foreach (var item in this.BlockRecordTemplates)
		{
			item.SetBlockToRecord(this, this.HeaderHandles);
		}

		this.RegisterTables();

		this.BuildTables();

		this.buildDictionaries();

		base.BuildDocument();

		this.registerRawObjects();

		this.HeaderHandles.UpdateHeader(this.DocumentToBuild.Header, this);
	}

	/// <summary>
	/// Objects of a type the library does not read, kept with their data, that no dictionary holds
	/// (a sun hangs on a viewport): the document keeps them so that a file of the same version carries them.
	/// </summary>
	private void registerRawObjects()
	{
		if (!this.KeepUnknownNonGraphicalObjects)
		{
			return;
		}

		foreach (ICadObjectTemplate template in this.cadObjectsTemplates.Values)
		{
			if (template.CadObject is not UnknownNonGraphicalObject obj
				|| obj.RawData == null
				|| obj.Document != null)
			{
				continue;
			}

			if (obj.Handle == 0 || this.DocumentToBuild.TryGetCadObject(obj.Handle, out CadObject _))
			{
				obj.RawData = null;
				continue;
			}

			this.DocumentToBuild.AddCadObject(obj);
		}
	}
}
