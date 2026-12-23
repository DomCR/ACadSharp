using ACadSharp.DataStorage;
using ACadSharp.Entities;
using ACadSharp.IO.Templates;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.Tables.Collections;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp.IO;

internal abstract class CadDocumentBuilder
{
	public event NotificationEventHandler OnNotification;

	public event ProgressEventHandler OnProgress;

	public AppIdsTable AppIds { get; set; } = new AppIdsTable();

	public BlockRecordsTable BlockRecords { get; set; } = new BlockRecordsTable();

	public CadReaderConfiguration Configuration { get; }

	public CadFileDataStorage DataStorage { get; set; }

	public DimensionStylesTable DimensionStyles { get; set; } = new DimensionStylesTable();

	public CadDocument DocumentToBuild { get; }

	public ulong InitialHandSeed { get; set; } = 0;

	public LayersTable Layers { get; set; } = new LayersTable();

	public LineTypesTable LineTypesTable { get; set; } = new LineTypesTable();

	public TextStylesTable TextStyles { get; set; } = new TextStylesTable();

	public UCSTable UCSs { get; set; } = new UCSTable();

	public ACadVersion Version { get; }

	public ViewsTable Views { get; set; } = new ViewsTable();

	public VPortsTable VPorts { get; set; } = new VPortsTable();

	protected Dictionary<ulong, CadObject> cadObjects = new();

	protected Dictionary<ulong, ICadObjectTemplate> cadObjectsTemplates = new();

	protected Dictionary<ulong, ICadDictionaryTemplate> dictionaryTemplates = new();

	protected Dictionary<ulong, ICadTableEntryTemplate> tableEntryTemplates = new();

	protected Dictionary<ulong, ICadTableTemplate> tableTemplates = new();

	protected Dictionary<ulong, ICadObjectTemplate> templatesMap = new();

	protected List<ICadObjectTemplate> unassignedObjects = new();

	public CadDocumentBuilder(ACadVersion version, CadDocument document, CadReaderConfiguration configuration)
	{
		this.Version = version;
		this.DocumentToBuild = document;
		this.Configuration = configuration;
	}

	public void AddTemplate(ICadObjectTemplate template)
	{
		this.NotifyProgress(ReadStage.Read, template);

		if (!this.addToMap(template))
		{
			return;
		}

		switch (template)
		{
			case ICadDictionaryTemplate dictionaryTemplate:
				this.dictionaryTemplates.Add(dictionaryTemplate.CadObject.Handle, dictionaryTemplate);
				break;
			case ICadTableTemplate tableTemplate:
				this.tableTemplates.Add(tableTemplate.CadObject.Handle, tableTemplate);
				break;
			case ICadTableEntryTemplate tableEntryTemplate:
				this.tableEntryTemplates.Add(tableEntryTemplate.CadObject.Handle, tableEntryTemplate);
				break;
			default:
				this.cadObjectsTemplates.Add(template.CadObject.Handle, template);
				break;
		}
	}

	public void BuildDataStorage()
	{
		if (this.DataStorage == null)
		{
			return;
		}

		foreach (var record in this.DataStorage.Records)
		{
			if (!record.Columns.TryGetValue(CadFileDataStorage.AcDbDsId, out var idColumn))
			{
				continue;
			}

			if (!record.Columns.TryGetValue(CadFileDataStorage.AsmData, out var dataColumn))
			{
				continue;
			}

			ulong handle = (ulong)idColumn.Handle;
			byte[] bytes = dataColumn.Data.ToArray();

			if (!this.DocumentToBuild.TryGetCadObject<ModelerGeometry>(handle, out var geometry))
			{
				this.Notify($"ModelerGeometry with handle {handle} not found in the document", NotificationType.Warning);
				continue;
			}

			geometry.AcisData = bytes;
		}
	}

	public virtual void BuildDocument()
	{
		foreach (ICadTableEntryTemplate template in this.tableEntryTemplates.Values)
		{
			template.Build(this);
		}

		foreach (CadTemplate template in this.cadObjectsTemplates.Values)
		{
			template.Build(this);
		}

		this.ensureReservedBlockRecords();
	}

	public void BuildTable<T>(Table<T> table)
		where T : TableEntry
	{
		if (this.tableTemplates.TryGetValue(table.Handle, out ICadTableTemplate template))
		{
			template.Build(this);
		}
		else
		{
			this.Notify($"Table {table.ObjectName} not found in the document", NotificationType.Warning);
		}
	}

	public void BuildTables()
	{
		this.BuildTable(this.AppIds);
		this.BuildTable(this.TextStyles);
		this.BuildTable(this.LineTypesTable);
		this.BuildTable(this.Layers);
		this.BuildTable(this.UCSs);
		this.BuildTable(this.Views);
		this.BuildTable(this.BlockRecords);
		this.BuildTable(this.DimensionStyles);
		this.BuildTable(this.VPorts);
	}

	public T GetObjectTemplate<T>(ulong handle) where T : CadTemplate
	{
		if (this.templatesMap.TryGetValue(handle, out ICadObjectTemplate template))
		{
			return (T)template;
		}

		return null;
	}

	public void Notify(string message, NotificationType notificationType = NotificationType.None, Exception exception = null)
	{
		this.OnNotification?.Invoke(this, new NotificationEventArgs(message, notificationType, exception));
	}

	public void NotifyProgress(ReadStage stage, ICadObjectTemplate template)
	{
		if (this.OnProgress == null)
		{
			return;
		}

		this.OnProgress?.Invoke(this, new ProgressEventArgs(stage, template.GetObjectData()));
	}

	public void RegisterTables()
	{
		this.DocumentToBuild.RegisterCollection(this.AppIds);
		this.DocumentToBuild.RegisterCollection(this.TextStyles);
		this.DocumentToBuild.RegisterCollection(this.LineTypesTable);
		this.DocumentToBuild.RegisterCollection(this.Layers);
		this.DocumentToBuild.RegisterCollection(this.UCSs);
		this.DocumentToBuild.RegisterCollection(this.Views);
		this.DocumentToBuild.RegisterCollection(this.BlockRecords);
		this.DocumentToBuild.RegisterCollection(this.DimensionStyles);
		this.DocumentToBuild.RegisterCollection(this.VPorts);
	}

	public bool TryGetCadObject<T>(ulong? handle, out T value) where T : CadObject
	{
		if (!handle.HasValue || handle == 0)
		{
			value = null;
			return false;
		}

		if (this.cadObjects.TryGetValue(handle.Value, out CadObject obj))
		{
			if (obj is UnknownEntity && !this.Configuration.KeepUnknownEntities)
			{
				value = null;
				return false;
			}

			if (obj is UnknownNonGraphicalObject && !this.Configuration.KeepUnknownNonGraphicalObjects)
			{
				value = null;
				return false;
			}

			if (obj is T)
			{
				value = (T)obj;
				return true;
			}
		}

		value = null;
		return false;
	}

	public bool TryGetObjectTemplate<T>(ulong? handle, out T value)
		where T : ICadObjectTemplate
	{
		if (!handle.HasValue || handle == 0)
		{
			value = default;
			return false;
		}

		if (this.templatesMap.TryGetValue(handle.Value, out ICadObjectTemplate template))
		{
			if (template is T)
			{
				value = (T)template;
				return true;
			}
		}

		value = default;
		return false;
	}

	public bool TryGetTableEntry<T>(string name, out T entry)
		where T : TableEntry
	{
		//Only to be used when the tables are build
		if (string.IsNullOrEmpty(name))
		{
			entry = null;
			return false;
		}

		Table<T> table = null;
		if (typeof(T) == typeof(AppId))
		{
			table = this.AppIds as Table<T>;
		}
		else if (typeof(T) == typeof(Layer))
		{
			table = this.Layers as Table<T>;
		}
		else if (typeof(T) == typeof(LineType))
		{
			table = this.LineTypesTable as Table<T>;
		}
		else if (typeof(T) == typeof(UCS))
		{
			table = this.UCSs as Table<T>;
		}
		else if (typeof(T) == typeof(View))
		{
			table = this.Views as Table<T>;
		}
		else if (typeof(T) == typeof(DimensionStyle))
		{
			table = this.DimensionStyles as Table<T>;
		}
		else if (typeof(T) == typeof(TextStyle))
		{
			table = this.TextStyles as Table<T>;
		}
		else if (typeof(T) == typeof(VPortsTable))
		{
			table = this.VPorts as Table<T>;
		}
		else if (typeof(T) == typeof(BlockRecord))
		{
			table = this.BlockRecords as Table<T>;
		}

		if (table == null)
		{
			entry = null;
			return false;
		}

		return table.TryGetValue(name, out entry);
	}

	protected void buildDictionaries()
	{
		foreach (ICadDictionaryTemplate dictionaryTemplate in dictionaryTemplates.Values)
		{
			dictionaryTemplate.Build(this);
		}

		if (this.DocumentToBuild.RootDictionary == null)
		{
			var root = this.dictionaryTemplates.Values.Select(t => t.CadObject).OfType<CadDictionary>().Where(d => d.Owner == null);
			if (root.Count() > 1 || !root.Any())
			{
				//The files before R13 don't have dictionaries
				if (this.Version >= ACadVersion.AC1012)
				{
					this.Notify($"The root dictionary could not be found.", NotificationType.Warning);
				}
			}
			else
			{
				this.DocumentToBuild.RootDictionary = root.FirstOrDefault();
			}
		}

		this.DocumentToBuild.UpdateCollections(true, false);
	}

	//A malformed file may not reference the reserved block records in the block
	//control object, backfill them so the document model/paper space are always
	//resolvable after a read.
	protected void ensureReservedBlockRecords()
	{
		BlockRecordsTable blockRecords = this.DocumentToBuild.BlockRecords;
		if (blockRecords == null)
		{
			return;
		}

		if (!blockRecords.Contains(BlockRecord.ModelSpaceName))
		{
			this.Notify($"{BlockRecord.ModelSpaceName} block record is missing, a default one will be created", NotificationType.Warning);
			this.addReservedBlockRecord(BlockRecord.ModelSpace);
		}

		if (!blockRecords.Contains(BlockRecord.PaperSpaceName))
		{
			this.Notify($"{BlockRecord.PaperSpaceName} block record is missing, a default one will be created", NotificationType.Warning);
			BlockRecord pspace = BlockRecord.PaperSpace;
			pspace.Layout.TabOrder = 1;
			this.addReservedBlockRecord(pspace);
		}
	}

	protected void createMissingHandles()
	{
		foreach (var template in this.unassignedObjects)
		{
			template.CadObject.Handle = this.InitialHandSeed + 1;
			this.AddTemplate(template);
		}

		this.unassignedObjects.Clear();
	}

	protected void registerTable<T, R>(T table)
		where T : Table<R>
		where R : TableEntry
	{
		if (table == null)
		{
			this.DocumentToBuild.RegisterCollection((T)Activator.CreateInstance(typeof(T)));
		}
		else
		{
			this.DocumentToBuild.RegisterCollection(table);
		}
	}

	private void addReservedBlockRecord(BlockRecord record)
	{
		//Register through the layout, as CadDocument.CreateDefaults does, so the
		//associated layout is added to the document with its block record
		var layouts = this.DocumentToBuild.Layouts;
		if (layouts != null && !layouts.ContainsKey(record.Layout.Name))
		{
			layouts.Add(record.Layout);
		}
		else
		{
			this.DocumentToBuild.BlockRecords.Add(record);
		}
	}

	private bool addToMap(ICadObjectTemplate template)
	{
		if (template.CadObject.Handle == 0)
		{
			this.unassignedObjects.Add(template);
			return false;
		}

		if (this.templatesMap.ContainsKey(template.CadObject.Handle))
		{
			this.Notify($"Repeated handle found {template.CadObject.Handle}.", NotificationType.Warning);
			template.CadObject.Handle = 0;
			this.unassignedObjects.Add(template);
			return false;
		}

		if (template.CadObject.Handle > this.InitialHandSeed)
		{
			this.InitialHandSeed = template.CadObject.Handle;
		}

		this.templatesMap.Add(template.CadObject.Handle, template);
		this.cadObjects.Add(template.CadObject.Handle, template.CadObject);
		return true;
	}
}