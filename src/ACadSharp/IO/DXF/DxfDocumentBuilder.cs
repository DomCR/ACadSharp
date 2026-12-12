using ACadSharp.Entities;
using ACadSharp.IO.Templates;
using ACadSharp.Objects;
using ACadSharp.Tables;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp.IO.DXF;

internal class DxfDocumentBuilder : CadDocumentBuilder
{
	public HashSet<Entity> ModelSpaceEntities { get; } = new();

	/// <summary>
	/// Entities without owner handle marked as paper space entities (group code 67), as in R12 files.
	/// </summary>
	public HashSet<Entity> PaperSpaceEntities { get; } = new();

	public CadBlockRecordTemplate ModelSpaceTemplate { get; set; }

	public List<CadTemplate> OrphanTemplates { get; set; } = new();

	public DxfDocumentBuilder(ACadVersion version, CadDocument document, DxfReaderConfiguration configuration)
		: base(version, document, configuration)
	{
	}

	public override void BuildDocument()
	{
		if (this.ModelSpaceTemplate == null)
		{
			BlockRecord record = BlockRecord.ModelSpace;
			this.BlockRecords.Add(record);
			this.ModelSpaceTemplate = new CadBlockRecordTemplate(record);
			this.AddTemplate(this.ModelSpaceTemplate);
		}

		this.createMissingHandles();

		this.ModelSpaceTemplate.OwnedObjectsHandlers.UnionWith(this.ModelSpaceEntities.Select(o => o.Handle));

		this.RegisterTables();

		this.BuildTables();

		this.buildDictionaries();

		//Assign the owners for the different objects
		foreach (CadTemplate template in this.OrphanTemplates)
		{
			this.assignOwner(template);
		}

		base.BuildDocument();

		if (((DxfReaderConfiguration)this.Configuration).CreateDefaults)
		{
			this.DocumentToBuild.CreateDefaults();
		}

		if (this.PaperSpaceEntities.Count > 0)
		{
			if (!this.DocumentToBuild.BlockRecords.TryGetValue(BlockRecord.PaperSpaceName, out BlockRecord paper))
			{
				this.DocumentToBuild.CreateDefaults();
				this.DocumentToBuild.BlockRecords.TryGetValue(BlockRecord.PaperSpaceName, out paper);
			}

			foreach (Entity e in this.PaperSpaceEntities)
			{
				if (e.Owner == null)
				{
					paper?.Entities.Add(e);
				}
			}
		}

		//R12 and older files have no OBJECTS section: the document gets the default objects that newer formats need
		//(dictionaries, layouts of the model and paper space, default multiline and multileader styles)
		if (this.Version != ACadVersion.Unknown && this.Version <= ACadVersion.AC1009)
		{
			this.createLegacyDefaults();
		}
	}

	private void createLegacyDefaults()
	{
		CadDocument doc = this.DocumentToBuild;
		doc.CreateDefaults();

		if (doc.BlockRecords.TryGetValue(BlockRecord.ModelSpaceName, out BlockRecord model) && model.Layout == null)
		{
			Layout layout = new Layout();
			layout.Name = Layout.ModelLayoutName;
			layout.AssociatedBlock = model;
			doc.Layouts.Add(layout);
		}

		if (doc.BlockRecords.TryGetValue(BlockRecord.PaperSpaceName, out BlockRecord paper) && paper.Layout == null)
		{
			Layout layout = new Layout();
			layout.Name = Layout.PaperLayoutName;
			layout.TabOrder = 1;
			layout.AssociatedBlock = paper;
			doc.Layouts.Add(layout);
		}

		if (!doc.MLineStyles.ContainsKey(MLineStyle.DefaultName))
		{
			doc.MLineStyles.Add(MLineStyle.Default);
		}

		if (!doc.MLeaderStyles.ContainsKey(MultiLeaderStyle.DefaultName))
		{
			doc.MLeaderStyles.Add(MultiLeaderStyle.Default);
		}

		//Viewports of these files have no annotation scale: they get the default one
		if (paper != null && doc.Scales != null)
		{
			if (!doc.Scales.TryGet(Scale.DefaultName, out Scale scale))
			{
				scale = Scale.Default;
				doc.Scales.Add(scale);
			}

			foreach (Viewport viewport in paper.Viewports)
			{
				if (viewport.Scale == null)
				{
					viewport.Scale = scale;
				}
			}
		}
	}

	public List<Entity> BuildEntities()
	{
		var entities = new List<Entity>();

		foreach (CadEntityTemplate item in this.cadObjectsTemplates.Values.OfType<CadEntityTemplate>())
		{
			item.Build(this);

			item.SetUnlinkedReferences();
		}

		foreach (var item in this.cadObjectsTemplates.Values
			.OfType<CadEntityTemplate>()
			.Where(o => o.CadObject.Owner == null))
		{
			item.CadObject.Handle = 0;
			entities.Add(item.CadObject);
		}

		return entities;
	}

	private void assignOwner(CadTemplate template)
	{
		if (template.CadObject.Owner != null || template.CadObject is CadDictionary || !template.OwnerHandle.HasValue)
			return;

		if (this.TryGetObjectTemplate(template.OwnerHandle, out CadTemplate owner))
		{
			switch (owner)
			{
				case CadDictionaryTemplate:
					//Entries of the dictionary are assigned in the template
					break;
				case CadBlockRecordTemplate record when template.CadObject is Entity entity:
					//The entries should be assigned in the blocks or entities section
					break;
				case CadPolyLineTemplate pline when template.CadObject is Vertex v:
					pline.OwnedObjectsHandlers.Add(v.Handle);
					break;
				case CadPolyLineTemplate pline when template.CadObject is Seqend seqend:
					pline.SeqendHandle = seqend.Handle;
					break;
				case CadInsertTemplate insert when template.CadObject is AttributeEntity att:
					insert.OwnedObjectsHandlers.Add(att.Handle);
					break;
				case CadInsertTemplate insert when template.CadObject is Seqend seqend:
					insert.SeqendHandle = seqend.Handle;
					break;
				default:
					this.Notify($"Owner {owner.GetType().Name} with handle {template.OwnerHandle} assignation not implemented for {template.CadObject.GetType().Name} with handle {template.CadObject.Handle}", NotificationType.Warning);
					break;
			}
		}
		else
		{
			this.Notify($"Owner {template.OwnerHandle} not found for {template.GetType().FullName} with handle {template.CadObject.Handle}", NotificationType.Warning);
		}
	}
}