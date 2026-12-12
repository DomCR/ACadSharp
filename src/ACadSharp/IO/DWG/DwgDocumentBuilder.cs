using ACadSharp.Entities;
using ACadSharp.IO.Templates;
using System.Collections.Generic;

namespace ACadSharp.IO.DWG;

internal class DwgDocumentBuilder : CadDocumentBuilder
{
	public List<CadBlockRecordTemplate> BlockRecordTemplates { get; set; } = new();

	public DwgHeaderHandlesCollection HeaderHandles { get; set; } = new();

	public List<Entity> ModelSpaceEntities { get; } = new();

	public List<Entity> PaperSpaceEntities { get; } = new();

	/// <summary>
	/// Set by the readers when recovery skipped or zero-filled damaged data.
	/// </summary>
	public bool DamageDetected { get; set; }

	public DwgDocumentBuilder(ACadVersion version, CadDocument document, DwgReaderConfiguration configuration)
		: base(version, document, configuration)
	{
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

		if (this.Configuration.Failsafe && this.DamageDetected)
		{
			this.attachOrphanEntities();
		}

		this.HeaderHandles.UpdateHeader(this.DocumentToBuild.Header, this);
	}

	/// <summary>
	/// Recovery: when the block record that owns entities was lost (damaged file), its entities are left without an owner.
	/// The entity mode stored with each entity tells which space it belonged to: model space entities are attached to the
	/// model space (created if it is missing too) and paper space entities to the paper space. Entities that belonged to a
	/// block definition (entity mode 0) are not moved into a space, they are skipped and reported.
	/// </summary>
	private void attachOrphanEntities()
	{
		List<Entity> model = new();
		List<Entity> paper = new();
		int skipped = 0;
		foreach (ICadObjectTemplate t in this.cadObjectsTemplates.Values)
		{
			if (t is not CadEntityTemplate et || et.CadObject is not Entity e || e.Owner != null || e is Vertex || e is AttributeEntity
				|| e is Seqend || e is ACadSharp.Blocks.Block || e is ACadSharp.Blocks.BlockEnd)
			{
				continue;
			}

			switch (et.EntityMode)
			{
				case 2:
					model.Add(e);
					break;
				case 1:
					paper.Add(e);
					break;
				default:
					//The owner handle survives in the entity: the header still names the model and paper space records
					if (et.OwnerHandle != null && et.OwnerHandle == this.HeaderHandles.MODEL_SPACE)
					{
						model.Add(e);
					}
					else if (et.OwnerHandle != null && et.OwnerHandle == this.HeaderHandles.PAPER_SPACE)
					{
						paper.Add(e);
					}
					else if (et.OwnerHandle == null || !this.TryGetCadObject(et.OwnerHandle, out CadObject owner) || owner is not ACadSharp.Tables.BlockRecord)
					{
						skipped++;
					}
					break;
			}
		}

		if (skipped > 0)
		{
			this.Notify($"{skipped} entities of lost block definitions were skipped", NotificationType.Warning);
		}

		if (model.Count == 0 && paper.Count == 0)
		{
			return;
		}

		CadDocument doc = this.DocumentToBuild;
		if (!doc.BlockRecords.Contains(ACadSharp.Tables.BlockRecord.ModelSpaceName))
		{
			//A stale "Model" layout would collide with the new model space
			if (doc.RootDictionary != null && doc.RootDictionary.TryGetEntry(ACadSharp.Objects.CadDictionary.AcadLayout, out ACadSharp.Objects.CadDictionary layouts)
				&& layouts != null && layouts.TryGetEntry(ACadSharp.Objects.Layout.ModelLayoutName, out ACadSharp.Objects.NonGraphicalObject _))
			{
				layouts.Remove(ACadSharp.Objects.Layout.ModelLayoutName);
			}
			doc.CreateDefaults();
		}

		this.attach(model, doc.ModelSpace, "model space");
		if (paper.Count > 0)
		{
			if (doc.BlockRecords.TryGetValue(ACadSharp.Tables.BlockRecord.PaperSpaceName, out ACadSharp.Tables.BlockRecord ps))
			{
				this.attach(paper, ps, "paper space");
			}
			else
			{
				this.Notify($"{paper.Count} paper space entities were skipped, the paper space is missing", NotificationType.Warning);
			}
		}
	}

	private void attach(List<Entity> entities, ACadSharp.Tables.BlockRecord record, string name)
	{
		int attached = 0;
		foreach (Entity e in entities)
		{
			try
			{
				record.Entities.Add(e);
				attached++;
			}
			catch (System.Exception ex)
			{
				this.Notify($"Orphan entity {e.Handle:X} could not be attached to the {name}: {ex.Message}", NotificationType.Error, ex);
			}
		}
		if (attached > 0)
		{
			this.Notify($"{attached} entities without owner attached to the {name}", NotificationType.Warning);
		}
	}
}
