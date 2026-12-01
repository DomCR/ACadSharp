using ACadSharp.Entities;
using ACadSharp.Entities.ProxyGraphics;
using ACadSharp.Objects;
using ACadSharp.Tables;
using CSUtilities.Extensions;

namespace ACadSharp.IO.Templates;

internal class CadEntityTemplate : CadTemplate<Entity>
{
	public string BookColorName { get; set; }

	public ulong? ColorHandle { get; set; }

	public byte EntityMode { get; set; }

	public ulong? LayerHandle { get; set; }

	public string LayerName { get; set; }

	public ulong? LineTypeHandle { get; set; }

	public string LineTypeName { get; set; }

	public byte? LtypeFlags { get; set; }

	public ulong? MaterialHandle { get; set; }

	public ulong? NextEntity { get; set; }

	public ulong? PrevEntity { get; set; }

	public byte[] ProxyGraphics { get; set; }

	public CadEntityTemplate(Entity entity) : base(entity)
	{
	}

	public override CadObjectData GetObjectData()
	{
		EntityData data = new EntityData(
			new ReferenceData(this.BookColorName, this.ColorHandle),
			this.CadObject.Color,
			this.CadObject.IsInvisible,
			new ReferenceData(this.LayerName, this.LayerHandle),
			new ReferenceData(this.LineTypeName, this.LineTypeHandle),
			this.CadObject.LineTypeScale,
			this.CadObject.LineWeight
			);
		return new CadObjectData(this.CadObject, this.OwnerHandle, this.XDictHandle, data);
	}

	public void SetUnlinkedReferences()
	{
		if (!string.IsNullOrEmpty(this.LayerName))
		{
			this.CadObject.Layer = new Layer(this.LayerName);
		}

		if (!string.IsNullOrEmpty(this.LineTypeName))
		{
			this.CadObject.LineType = new LineType(this.LineTypeName);
		}
	}

	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);

		if (this.getTableReference(builder, this.LayerHandle, this.LayerName, out Layer layer))
		{
			this.CadObject.Layer = layer;
		}
		else if (!string.IsNullOrEmpty(this.LayerName))
		{
			builder.Notify($"Layer {this.LayerName} not found in the LAYER table, created for {this.CadObject.GetType().FullName} with handle {this.CadObject.Handle}", NotificationType.Warning);
			this.CadObject.Layer = builder.Layers.TryAdd(new Layer(this.LayerName));
		}

		switch (this.LtypeFlags)
		{
			case 0:
				//Get the linetype by layer
				this.LineTypeName = LineType.ByLayerName;
				break;
			case 1:
				//Get the linetype by block
				this.LineTypeName = LineType.ByBlockName;
				break;
			case 2:
				//Get the linetype by continuous
				this.LineTypeName = LineType.ContinuousName;
				break;
		}

		if (this.getTableReference<LineType>(builder, this.LineTypeHandle, this.LineTypeName, out LineType ltype))
		{
			this.CadObject.LineType = ltype;
		}

		BookColor color;
		if (builder.TryGetCadObject(this.ColorHandle, out color))
		{
			this.CadObject.BookColor = color;
		}
		else if (!this.BookColorName.IsNullOrEmpty() &&
			builder.DocumentToBuild != null &&
			builder.DocumentToBuild.Colors != null &&
			builder.DocumentToBuild.Colors.TryGet(this.BookColorName, out color))
		{
			this.CadObject.BookColor = color;
		}

		if (builder.TryGetCadObject(this.MaterialHandle, out Material material))
		{
			this.CadObject.Material = material;
		}

		if (this.ProxyGraphics != null && !builder.IgnoreProxyGraphics)
		{
			try
			{
				this.CadObject.ProxyGeometries.AddRange(ProxyGeometryReader.ReadGeometries(builder, this.ProxyGraphics));
			}
			catch (System.IO.EndOfStreamException ex)
			{
				builder.Notify($"Incomplete proxy graphics for {this.CadObject.ObjectName} at handle {this.CadObject.Handle:X}: {ex.Message}", NotificationType.Warning);
			}
		}
	}
}

internal class CadEntityTemplate<T> : CadEntityTemplate
		where T : Entity, new()
{
	public new T CadObject { get { return (T)base.CadObject; } set { base.CadObject = value; } }

	public CadEntityTemplate() : base(new T())
	{
	}

	public CadEntityTemplate(T entity) : base(entity)
	{
	}
}
