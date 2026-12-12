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

		if (this.Configuration.Failsafe)
		{
			this.attachOrphanEntities();
		}

		this.HeaderHandles.UpdateHeader(this.DocumentToBuild.Header, this);
	}

	/// <summary>
	/// Recovery: when the block record that owns entities was lost (damaged file), its entities are left without an owner.
	/// They are attached to the model space (created if it is missing too).
	/// </summary>
	private void attachOrphanEntities()
	{
		List<Entity> orphans = new();
		foreach (ICadObjectTemplate t in this.cadObjectsTemplates.Values)
		{
			if (t is CadEntityTemplate et && et.CadObject is Entity e && e.Owner == null && e is not Vertex && e is not AttributeEntity
				&& e is not Seqend && e is not ACadSharp.Blocks.Block && e is not ACadSharp.Blocks.BlockEnd
				&& (et.OwnerHandle == null || !this.TryGetCadObject(et.OwnerHandle, out CadObject owner) || owner is not ACadSharp.Tables.BlockRecord))
			{
				orphans.Add(e);
			}
		}
		if (orphans.Count == 0)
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

		foreach (Entity e in orphans)
		{
			try
			{
				doc.ModelSpace.Entities.Add(e);
			}
			catch (System.Exception ex)
			{
				this.Notify($"Orphan entity {e.Handle:X} could not be attached to the model space: {ex.Message}", NotificationType.Error, ex);
			}
		}
		this.Notify($"{orphans.Count} entities without owner attached to the model space", NotificationType.Warning);
	}
}
