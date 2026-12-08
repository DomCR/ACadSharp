using ACadSharp.Classes;
using ACadSharp.DataStorage;
using ACadSharp.Entities;
using ACadSharp.Header;
using ACadSharp.Objects;
using ACadSharp.Objects.Collections;
using ACadSharp.Tables;
using ACadSharp.Tables.Collections;
using CSUtilities.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp;

/// <summary>
/// Represents a CAD drawing document, providing access to all collections, tables, and configuration objects within the
/// drawing. Supports management of entities, layers, styles, dictionaries, and other core CAD structures.
/// </summary>
/// <remarks>The CadDocument class serves as the root container for all objects and settings in a CAD drawing. It
/// provides methods to retrieve, configure, and manage drawing content, including entities, tables, and dictionaries.
/// Many collections are initialized automatically, but some may be null if the corresponding dictionary entry does not
/// exist in the root dictionary.</remarks>
public class CadDocument : IHandledCadObject
{
	/// <summary>
	/// The collection of all registered applications in the drawing.
	/// </summary>
	public AppIdsTable AppIds { get; private set; }

	/// <summary>
	/// The collection of all block records in the drawing.
	/// </summary>
	public BlockRecordsTable BlockRecords { get; private set; }

	/// <summary>
	/// Dxf classes defined in this document.
	/// </summary>
	public DxfClassCollection Classes { get; }

	/// <summary>
	/// The collection of all book colors in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadColor"/> doesn't exist in the root dictionary.
	/// </remarks>
	public ColorCollection Colors { get; private set; }

	/// <summary>
	/// The collection of the system variables in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.VariableDictionary"/> doesn't exist in the root dictionary.
	/// </remarks>
	public DictionaryVariableCollection DictionaryVariables { get; private set; }

	/// <summary>
	/// The collection of all dimension styles in the drawing.
	/// </summary>
	public DimensionStylesTable DimensionStyles { get; private set; }

	/// <summary>
	/// Collection with all the entities in the drawing
	/// </summary>
	public CadObjectCollection<Entity> Entities { get { return this.ModelSpace.Entities; } }

	/// <summary>
	/// The collection of all groups in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadGroup"/> doesn't exist in the root dictionary.
	/// </remarks>
	public GroupCollection Groups { get; private set; }

	/// <summary>
	/// The document handle is always 0, this field makes sure that no object overrides this value.
	/// </summary>
	public ulong Handle { get { return 0; } }

	/// <summary>
	/// Contains all the header variables for this document.
	/// </summary>
	public CadHeader Header { get; internal set; }

	/// <summary>
	/// The collection of all images in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadImageDict"/> doesn't exist in the root dictionary.
	/// </remarks>
	public ImageDefinitionCollection ImageDefinitions { get; private set; }

	/// <summary>
	/// The collection of all layers in the drawing.
	/// </summary>
	public LayersTable Layers { get; private set; }

	/// <summary>
	/// The collection of all layouts in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadLayout"/> doesn't exist in the root dictionary.
	/// </remarks>
	public LayoutCollection Layouts { get; private set; }

	/// <summary>
	/// The collection of all line types in the drawing.
	/// </summary>
	public LineTypesTable LineTypes { get; private set; }

	/// <summary>
	/// The collection of all materials in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadMaterial"/> doesn't exist in the root dictionary.
	/// </remarks>
	public MaterialCollection Materials { get; private set; }

	/// <summary>
	/// The collection of all Multi leader styles in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadMLeaderStyle"/> doesn't exist in the root dictionary.
	/// </remarks>
	public MLeaderStyleCollection MLeaderStyles { get; private set; }

	/// <summary>
	/// The collection of all Multi line styles in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadMLineStyle"/> doesn't exist in the root dictionary.
	/// </remarks>
	public MLineStyleCollection MLineStyles { get; private set; }

	/// <summary>
	/// Model space block record containing the drawing
	/// </summary>
	public BlockRecord ModelSpace { get { return this.BlockRecords[BlockRecord.ModelSpaceName]; } }

	/// <summary>
	/// Default paper space of the model
	/// </summary>
	public BlockRecord PaperSpace { get { return this.BlockRecords[BlockRecord.PaperSpaceName]; } }

	/// <summary>
	/// The collection of all images in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadImageDict"/> doesn't exist in the root dictionary.
	/// </remarks>
	public PdfDefinitionCollection PdfDefinitions { get; private set; }

	/// <summary>
	/// Root dictionary of the document.
	/// </summary>
	public CadDictionary RootDictionary
	{
		get { return this._rootDictionary; }
		internal set
		{
			this._rootDictionary = value;
			this._rootDictionary.Owner = this;
			this.RegisterCollection(this._rootDictionary);
		}
	}

	/// <summary>
	/// The collection of all scales in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadScaleList"/> doesn't exist in the root dictionary.
	/// </remarks>
	public ScaleCollection Scales { get; private set; }

	/// <summary>
	/// Accesses drawing properties such as the Title, Subject, Author, and Keywords properties.
	/// </summary>
	public CadSummaryInfo SummaryInfo { get; set; }

	/// <summary>
	/// The collection of all table styles in the drawing.
	/// </summary>
	/// <remarks>
	/// The collection is null if the <see cref="CadDictionary.AcadTableStyle"/> doesn't exist in the root dictionary.
	/// </remarks>
	public TableStyleCollection TableStyles { get; private set; }

	/// <summary>
	/// The collection of all text styles in the drawing.
	/// </summary>
	public TextStylesTable TextStyles { get; private set; }

	/// <summary>
	/// The collection of all user coordinate systems (UCSs) in the drawing.
	/// </summary>
	public UCSTable UCSs { get; private set; }

	/// <summary>
	/// The collection of all views in the drawing.
	/// </summary>
	public ViewsTable Views { get; private set; }

	/// <summary>
	/// The collection of all vports in the drawing.
	/// </summary>
	public VPortsTable VPorts { get; private set; }

	internal ViewportEntityControl VEntityControl { get; set; }

	//Contains all the objects in the document
	private readonly Dictionary<ulong, IHandledCadObject> _cadObjects = new Dictionary<ulong, IHandledCadObject>();

	private CadDictionary _rootDictionary = null;

	/// <summary>
	/// Creates a document with the default objects
	/// </summary>
	/// <remarks>
	/// Default version <see cref="ACadVersion.AC1032"/>
	/// </remarks>
	public CadDocument() : this(ACadVersion.AC1032) { }

	/// <summary>
	/// Creates a document with the default objects and a specific version
	/// </summary>
	/// <param name="version">Version of the document</param>
	public CadDocument(ACadVersion version) : this(true)
	{
		this.Header.Version = version;
	}

	internal CadDocument(bool createDefaults)
	{
		this._cadObjects.Add(this.Handle, this);
		this.Classes = new DxfClassCollection(this);

		if (createDefaults)
		{
			this.CreateDefaults();
		}
	}

	/// <summary>
	/// Create the default entries and objects for the <see cref="CadDocument"/>.
	/// </summary>
	public void CreateDefaults()
	{
		//Header and summary
		if (this.Header is null)
		{
			this.Header = new CadHeader(this);
		}

		this.SummaryInfo = new CadSummaryInfo();

		//The order of the elements is relevant for the handles assignation

		//Initialize tables
		this.BlockRecords ??= new BlockRecordsTable(this);
		this.Layers ??= new LayersTable(this);
		this.DimensionStyles ??= new DimensionStylesTable(this);
		this.TextStyles ??= new TextStylesTable(this);
		this.LineTypes ??= new LineTypesTable(this);
		this.Views ??= new ViewsTable(this);
		this.UCSs ??= new UCSTable(this);
		this.VPorts ??= new VPortsTable(this);
		this.AppIds ??= new AppIdsTable(this);

		//Root dictionary
		if (this.RootDictionary == null)
		{
			this.RootDictionary = CadDictionary.CreateRoot();
		}
		else
		{
			CadDictionary.CreateDefaultEntries(this.RootDictionary);
		}

		this.UpdateCollections(true, true);

		//Default variables
		this.AppIds.CreateDefaultEntries();
		this.LineTypes.CreateDefaultEntries();
		this.Layers.CreateDefaultEntries();
		this.TextStyles.CreateDefaultEntries();
		this.DimensionStyles.CreateDefaultEntries();
		this.VPorts.CreateDefaultEntries();

		//Blocks
		if (!this.BlockRecords.Contains(BlockRecord.ModelSpaceName))
		{
			BlockRecord model = BlockRecord.ModelSpace;
			this.Layouts.Add(model.Layout);
		}

		if (!this.BlockRecords.Contains(BlockRecord.PaperSpaceName))
		{
			BlockRecord pspace = BlockRecord.PaperSpace;
			pspace.Layout.TabOrder = 1;
			this.Layouts.Add(pspace.Layout);
		}
	}

	/// <summary>
	/// Gets an object in the document by it's handle
	/// </summary>
	/// <param name="handle"></param>
	/// <returns>the cadObject or null if doesn't exists in the document</returns>
	public CadObject GetCadObject(ulong handle)
	{
		return this.GetCadObject<CadObject>(handle);
	}

	/// <summary>
	/// Gets an object in the document by it's handle
	/// </summary>
	/// <typeparam name="T"></typeparam>
	/// <param name="handle"></param>
	/// <returns>the cadObject or null if doesn't exists in the document</returns>
	public T GetCadObject<T>(ulong handle)
		where T : CadObject
	{
		if (this._cadObjects.TryGetValue(handle, out IHandledCadObject obj))
		{
			return obj as T;
		}

		return null;
	}

	/// <summary>
	/// Retrieves the current object of the specified type from the document's configuration.
	/// </summary>
	/// <typeparam name="T">The type of the object to retrieve. Must be a type that implements <see cref="CadObject"/> and <see
	/// cref="INamedCadObject"/>.</typeparam>
	/// <returns>The current object of the specified type, or throws an exception if the type is not supported.</returns>
	/// <exception cref="NotSupportedException">Thrown if the specified type <typeparamref name="T"/> is not a configurable type in the document.</exception>
	public T GetCurrent<T>()
		where T : CadObject, INamedCadObject
	{
		switch (typeof(T))
		{
			case Type t when t.Equals(typeof(Layer)):
				return this.Header.CurrentLayer as T;
			case Type t when t.Equals(typeof(LineType)):
				return this.Header.CurrentLineType as T;
			case Type t when t.Equals(typeof(TextStyle)):
				return this.Header.CurrentTextStyle as T;
			case Type t when t.Equals(typeof(DimensionStyle)):
				return this.Header.CurrentDimensionStyle as T;
			case Type t when t.Equals(typeof(MLineStyle)):
				return this.Header.CurrentMLineStyle as T;
			case Type t when t.Equals(typeof(MultiLeaderStyle)):
				if (this.DictionaryVariables.TryGet(DictionaryVariable.CurrentMultiLeaderStyle, out DictionaryVariable variable))
				{
					if (this.MLeaderStyles.TryGet(variable.Value, out MultiLeaderStyle style))
					{
						return style as T;
					}
				}
				return null;
			case Type t when t.Equals(typeof(TableStyle)):
				if (this.DictionaryVariables.TryGet(DictionaryVariable.CurrentTableStyle, out variable))
				{
					if (this.TableStyles.TryGet(variable.Value, out TableStyle style))
					{
						return style as T;
					}
				}
				return null;
			default:
				throw new NotSupportedException($"The type {typeof(T)} is not a configurable type in the document.");
		}
	}

	/// <summary>
	/// Gets every object of a type in the document, including those no collection holds.
	/// </summary>
	/// <typeparam name="T">Type of the objects.</typeparam>
	/// <returns>The objects of the type, in no particular order.</returns>
	public IEnumerable<T> GetCadObjects<T>()
		where T : CadObject
	{
		return this._cadObjects.Values.OfType<T>().ToArray();
	}

	/// <summary>
	/// Gets the number of instances of a specific DXF object type in the document.
	/// </summary>
	/// <param name="dxfName">The name of the DXF object type.</param>
	/// <returns>The number of instances of the specified DXF object type.</returns>
	public int GetInstanceCount(string dxfName)
	{
		return this._cadObjects.Values
			.OfType<CadObject>()
			.Count(c => c.ObjectName == dxfName);
	}

	/// <summary>
	/// Reassign all the handles in the document to avoid the variable <see cref="CadHeader.HandleSeed"/> to grow past its limit.
	/// </summary>
	public void RestoreHandles()
	{
		var source = new List<IHandledCadObject>(this._cadObjects.Values);
		this._cadObjects.Clear();
		this.Header.HandleSeed = 0;

		this._cadObjects.Add(this.Header.HandleSeed, this);

		var nextHandle = this.Header.HandleSeed + 1;

		foreach (var item in source.Skip(1))
		{
			(item as CadObject).Handle = nextHandle;
			nextHandle += 1;

			this._cadObjects.Add(item.Handle, item);
		}

		this.Header.HandleSeed = nextHandle;
	}

	/// <summary>
	/// This method sets the current configurable object of the specified type in the document's configuration.
	/// </summary>
	/// <typeparam name="T"></typeparam>
	/// <param name="obj"></param>
	/// <exception cref="NotSupportedException"></exception>
	public void SetCurrent<T>(T obj)
		where T : CadObject, INamedCadObject
	{
		switch (obj)
		{
			case Layer layer:
				this.Header.CurrentLayerName = this.Layers.TryAdd(layer).Name;
				break;
			case LineType lineType:
				this.Header.CurrentLineTypeName = this.LineTypes.TryAdd(lineType).Name; ;
				break;
			case TextStyle textStyle:
				this.Header.CurrentTextStyleName = this.TextStyles.TryAdd(textStyle).Name;
				break;
			case DimensionStyle dimensionStyle:
				this.Header.CurrentDimensionStyleName = this.DimensionStyles.TryAdd(dimensionStyle).Name;
				break;
			case MLineStyle mlineStyle:
				this.Header.CurrentMLineStyleName = this.MLineStyles.TryAdd(mlineStyle).Name;
				break;
			case MultiLeaderStyle multiLeaderStyle:
				if (this.DictionaryVariables.TryGet(DictionaryVariable.CurrentMultiLeaderStyle, out DictionaryVariable variable))
				{
					variable.Value = multiLeaderStyle.Name;
				}
				else
				{
					variable = new DictionaryVariable(DictionaryVariable.CurrentMultiLeaderStyle, multiLeaderStyle.Name);
					this.DictionaryVariables.Add(variable);
				}
				this.MLeaderStyles.TryAdd(multiLeaderStyle);
				break;
			case TableStyle tableStyle:
				if (this.DictionaryVariables.TryGet(DictionaryVariable.CurrentTableStyle, out variable))
				{
					variable.Value = tableStyle.Name;
				}
				else
				{
					variable = new DictionaryVariable(DictionaryVariable.CurrentTableStyle, tableStyle.Name);
					this.DictionaryVariables.Add(variable);
				}
				this.TableStyles.TryAdd(tableStyle);
				break;
			default:
				throw new NotSupportedException($"The type {typeof(T)} is not a configurable type in the document.");
		}
	}

	/// <inheritdoc/>
	public override string ToString()
	{
		return $"{this.Header.ToString()}";
	}

	/// <summary>
	/// Gets an object in the document by it's handle
	/// </summary>
	/// <typeparam name="T"></typeparam>
	/// <param name="handle"></param>
	/// <param name="cadObject"></param>
	/// <returns></returns>
	public bool TryGetCadObject<T>(ulong handle, out T cadObject)
		where T : CadObject
	{
		cadObject = null;

		if (handle == this.Handle)
			return false;

		if (this._cadObjects.TryGetValue(handle, out IHandledCadObject obj) && obj is T)
		{
			cadObject = (T)obj;
			return true;
		}

		return false;
	}

	/// <summary>
	/// Updates the collections in the document and link them to it's dictionary.
	/// </summary>
	/// <param name="createDictionaries"></param>
	public void UpdateCollections(bool createDictionaries, bool createDefaults)
	{
		if (createDictionaries && this.RootDictionary == null)
		{
			this.RootDictionary = CadDictionary.CreateRoot();
		}
		else if (this.RootDictionary == null)
		{
			return;
		}

		if (this.updateCollection(CadDictionary.AcadLayout, createDictionaries, out CadDictionary layout))
		{
			this.Layouts = new LayoutCollection(layout);
		}

		if (this.updateCollection(CadDictionary.AcadGroup, createDictionaries, out CadDictionary groups))
		{
			this.Groups = new GroupCollection(groups);
		}

		if (this.updateCollection(CadDictionary.AcadScaleList, createDictionaries, out CadDictionary scales))
		{
			this.Scales = new ScaleCollection(scales);
			if (createDefaults) { this.Scales.CreateDefaults(); }
		}

		if (this.updateCollection(CadDictionary.AcadMLineStyle, createDictionaries, out CadDictionary mlineStyles))
		{
			this.MLineStyles = new MLineStyleCollection(mlineStyles);
			if (createDefaults) { this.MLineStyles.CreateDefaults(); }
		}

		if (this.updateCollection(CadDictionary.AcadMLeaderStyle, createDictionaries, out CadDictionary mleaderStyles))
		{
			this.MLeaderStyles = new MLeaderStyleCollection(mleaderStyles);
			if (createDefaults) { this.MLeaderStyles.CreateDefaults(); }
		}

		if (this.updateCollection(CadDictionary.AcadTableStyle, createDictionaries, out CadDictionary tableStyles))
		{
			this.TableStyles = new TableStyleCollection(tableStyles);
			if (createDefaults) { this.TableStyles.CreateDefaults(); }
		}

		if (this.updateCollection(CadDictionary.AcadImageDict, createDictionaries, out CadDictionary imageDefinitions))
		{
			this.ImageDefinitions = new ImageDefinitionCollection(imageDefinitions);
		}

		if (this.updateCollection(CadDictionary.AcadPdfDefinitions, createDictionaries, out CadDictionary pdfDefinitions))
		{
			this.PdfDefinitions = new PdfDefinitionCollection(pdfDefinitions);
		}

		if (this.updateCollection(CadDictionary.AcadColor, createDictionaries, out CadDictionary colors))
		{
			this.Colors = new ColorCollection(colors);
		}

		if (this.updateCollection(CadDictionary.VariableDictionary, createDictionaries, out CadDictionary variables))
		{
			this.DictionaryVariables = new DictionaryVariableCollection(variables);
			if (createDefaults) { this.DictionaryVariables.CreateDefaults(); }
		}

		if (this.updateCollection(CadDictionary.AcadMaterial, createDictionaries, out CadDictionary materials))
		{
			this.Materials = new MaterialCollection(materials);
			if (createDefaults) { this.Materials.CreateDefaults(); }
		}
	}

	/// <summary>
	/// Updates the <see cref="DxfClass"/> in the document and their instance count.
	/// </summary>
	/// <param name="reset">Resets the list and clears any unnecessary classes.</param>
	public void UpdateDxfClasses(bool reset)
	{
		this.UpdateDxfClasses(reset, false);
	}

	/// <summary>
	/// Updates the <see cref="DxfClass"/> in the document and their instance count.
	/// </summary>
	/// <param name="reset">Resets the list and clears any unnecessary classes.</param>
	/// <param name="rawObjects">Count the objects kept as read that a DWG file of the document's version carries.</param>
	internal void UpdateDxfClasses(bool reset, bool rawObjects)
	{
		if (reset)
		{
			this.Classes.Clear();
		}
		else
		{
			this.Classes.ForEach(c => c.InstanceCount = 0);
		}

		foreach (IDxfClassDefined item in this._cadObjects.Values.OfType<IDxfClassDefined>())
		{
			this.Classes.IncreaseInstanceCount(item.GetDxfClass());
		}

		//Objects kept as read are written to a file of their own version
		foreach (UnknownNonGraphicalObject item in this._cadObjects.Values.OfType<UnknownNonGraphicalObject>())
		{
			if (rawObjects && item.DxfClass != null && item.RawData != null && item.RawData.Version == this.Header.Version)
			{
				this.Classes.IncreaseInstanceCount(item.DxfClass);
			}
		}

		this.Classes.ResetClassNumbers();
	}

	/// <summary>
	/// Updates the image definition reactors for all raster images in the current collection.
	/// </summary>
	/// <remarks>
	/// This method removes existing <see cref="ImageDefinitionReactor"/> instances from the document
	/// and creates new reactors for each <see cref="RasterImage"/>. The new reactors are associated with their
	/// corresponding image definitions and added to the document.
	/// </remarks>
	public void UpdateImageReactors()
	{
		var reactors = this._cadObjects.Values.OfType<ImageDefinitionReactor>().ToList();
		foreach (var item in reactors)
		{
			this._cadObjects.Remove(item.Handle);
		}

		var values = this._cadObjects.Values.OfType<RasterImage>().ToList();
		foreach (RasterImage image in values)
		{
			if (image.Definition == null)
			{
				continue;
			}

			image.DefinitionReactor = new ImageDefinitionReactor(image);
			this.AddCadObject(image.DefinitionReactor);
			image.Definition.AddReactor(image.DefinitionReactor);
		}
	}

	internal void AddCadObject(CadObject cadObject)
	{
		if (cadObject.Document != null)
		{
			throw new ArgumentException($"The item with handle {cadObject.Handle} is already assigned to a document");
		}

		if (cadObject.Handle == 0 || this._cadObjects.ContainsKey(cadObject.Handle))
		{
			var nextHandle = this.Header.HandleSeed;

			cadObject.Handle = nextHandle;
			this.Header.HandleSeed = nextHandle + 1;
		}
		else if (cadObject.Handle >= this.Header.HandleSeed)
		{
			this.Header.HandleSeed = cadObject.Handle + 1;
		}

		this._cadObjects.Add(cadObject.Handle, cadObject);

		if (cadObject is BlockRecord record)
		{
			this.AddCadObject(record.BlockEntity);
			this.AddCadObject(record.BlockEnd);
		}

		cadObject.AssignDocument(this);
	}

	internal CadFileDataStorage CreateDataStorage()
	{
		var geometries = this._cadObjects.Values.OfType<ModelerGeometry>()
			.Where(geometry => geometry.AcisData != null
					&& geometry.AcisData.Length > 0);

		if (!geometries.Any())
		{
			return null;
		}

		CadFileDataStorage dataStorage = new CadFileDataStorage(geometries);

		return dataStorage;
	}

	internal void RegisterCollection<T>(IObservableCadCollection<T> collection)
			where T : CadObject
	{
		switch (collection)
		{
			case AppIdsTable:
				this.AppIds = (AppIdsTable)collection;
				this.AppIds.Owner = this;
				break;
			case BlockRecordsTable:
				this.BlockRecords = (BlockRecordsTable)collection;
				this.BlockRecords.Owner = this;
				break;
			case DimensionStylesTable:
				this.DimensionStyles = (DimensionStylesTable)collection;
				this.DimensionStyles.Owner = this;
				break;
			case LayersTable:
				this.Layers = (LayersTable)collection;
				this.Layers.Owner = this;
				break;
			case LineTypesTable:
				this.LineTypes = (LineTypesTable)collection;
				this.LineTypes.Owner = this;
				break;
			case TextStylesTable:
				this.TextStyles = (TextStylesTable)collection;
				this.TextStyles.Owner = this;
				break;
			case UCSTable:
				this.UCSs = (UCSTable)collection;
				this.UCSs.Owner = this;
				break;
			case ViewsTable:
				this.Views = (ViewsTable)collection;
				this.Views.Owner = this;
				break;
			case VPortsTable:
				this.VPorts = (VPortsTable)collection;
				this.VPorts.Owner = this;
				break;
		}

		collection.OnAdd += this.onAdd;
		collection.OnRemove += this.onRemove;

		if (collection is CadObject cadObject)
		{
			this.AddCadObject(cadObject);
		}

		if (collection is ISeqendCollection seqendColleciton)
		{
			seqendColleciton.OnSeqendAdded += this.onAdd;
			seqendColleciton.OnSeqendRemoved += this.onRemove;

			if (seqendColleciton.Seqend != null)
			{
				this.AddCadObject(seqendColleciton.Seqend);
			}
		}

		foreach (T item in collection)
		{
			if (item is CadDictionary dictionary)
			{
				this.RegisterCollection(dictionary);
			}
			else
			{
				this.AddCadObject(item);
			}
		}
	}

	internal void RemoveCadObject(CadObject cadObject)
	{
		if (!this.TryGetCadObject(cadObject.Handle, out CadObject _)
			|| !this._cadObjects.Remove(cadObject.Handle))
		{
			return;
		}

		cadObject.UnassignDocument();
	}

	internal void UnregisterCollection<T>(IObservableCadCollection<T> collection)
			where T : CadObject
	{
		switch (collection)
		{
			case AppIdsTable:
			case BlockRecordsTable:
			case DimensionStylesTable:
			case LayersTable:
			case LineTypesTable:
			case TextStylesTable:
			case UCSTable:
			case ViewsTable:
			case VPortsTable:
				throw new InvalidOperationException($"The collection {collection.GetType()} cannot be removed from a document.");
		}

		collection.OnAdd -= this.onAdd;
		collection.OnRemove -= this.onRemove;

		if (collection is CadObject cadObject)
		{
			this.RemoveCadObject(cadObject);
		}

		if (collection is ISeqendCollection seqendColleciton)
		{
			seqendColleciton.OnSeqendAdded -= this.onAdd;
			seqendColleciton.OnSeqendRemoved -= this.onRemove;

			if (seqendColleciton.Seqend != null)
			{
				this.RemoveCadObject(seqendColleciton.Seqend);
			}
		}

		foreach (T item in collection)
		{
			if (item is CadDictionary dictionary)
			{
				this.UnregisterCollection(dictionary);
			}
			else
			{
				this.RemoveCadObject(item);
			}
		}
	}

	private void onAdd(object sender, CollectionChangedEventArgs e)
	{
		if (e.Item is CadDictionary dictionary)
		{
			this.RegisterCollection(dictionary);
		}
		else
		{
			this.AddCadObject(e.Item);
		}
	}

	private void onRemove(object sender, CollectionChangedEventArgs e)
	{
		if (e.Item is CadDictionary dictionary)
		{
			this.UnregisterCollection(dictionary);
		}
		else
		{
			this.RemoveCadObject(e.Item);
		}
	}

	private bool updateCollection(string dictName, bool createDictionary, out CadDictionary dictionary)
	{
		if (this.RootDictionary.TryGetEntry(dictName, out dictionary))
		{
			return true;
		}
		else if (createDictionary)
		{
			dictionary = new CadDictionary(dictName);
			this.RootDictionary.Add(dictionary);
		}

		return dictionary != null;
	}
}