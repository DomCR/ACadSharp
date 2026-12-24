using ACadSharp.Classes;
using ACadSharp.Entities;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using System.Collections.Generic;

namespace ACadSharp.IO.Templates;

internal abstract class CadTemplate : ICadObjectTemplate
{
	public CadObject CadObject { get; set; }

	public DxfClass DxfClass { get; set; }

	public Dictionary<ulong, List<ExtendedDataRecord>> EDataTemplate { get; set; } = new();

	public Dictionary<string, List<ExtendedDataRecord>> EDataTemplateByAppName { get; set; } = new();

	public bool HasBeenBuilt { get; private set; } = false;

	public bool HasDsBinaryData { get; set; }

	public ulong? OwnerHandle { get; set; }

	public HashSet<ulong> ReactorsHandles { get; set; } = new();

	public ulong? XDictHandle { get; set; }

	public CadTemplate(CadObject cadObject)
	{
		this.CadObject = cadObject;
	}

	public void Build(CadDocumentBuilder builder)
	{
		if (this.HasBeenBuilt)
		{
			return;
		}
		else
		{
			this.HasBeenBuilt = true;
		}

		try
		{
			this.build(builder);
		}
		catch (System.Exception)
		{
			if (!builder.Configuration.Failsafe)
				throw;

			builder.Notify($"Failed to build {this.CadObject.GetType().FullName} with handle {this.CadObject.Handle}", NotificationType.Error);
		}

		if (this.DxfClass != null && this.CadObject is not IDxfClassDefined)
		{
			switch (this.CadObject)
			{
				case ProxyEntity:
				case UnknownEntity:
				case UnknownNonGraphicalObject:
					break;
				default:
					builder.Notify($"{this.CadObject.GetType().FullName} does not implement {nameof(IDxfClassDefined)}", NotificationType.Warning);
					break;
			}
		}

		builder.NotifyProgress(ReadStage.Build, this);
	}

	public virtual CadObjectData GetObjectData()
	{
		return new CadObjectData(this.CadObject, this.OwnerHandle, this.XDictHandle);
	}

	public override string ToString()
	{
		return $"{this.CadObject?.ToString()}";
	}

	protected virtual void build(CadDocumentBuilder builder)
	{
		if (builder.TryGetCadObject(this.XDictHandle, out CadDictionary cadDictionary))
		{
			this.CadObject.XDictionary = cadDictionary;
		}

		foreach (ulong handle in this.ReactorsHandles)
		{
			if (builder.TryGetCadObject(handle, out CadObject reactor))
			{
				this.CadObject.AddReactor(reactor);
			}
			else
			{
				builder.Notify($"Reactor with handle {handle} not found", NotificationType.Warning);
			}
		}

		foreach (var item in this.EDataTemplate)
		{
			if (builder.TryGetCadObject(item.Key, out AppId app))
			{
				// R2018 text styles can carry a terminated TTF family in the ACAD
				// 1000/1071 pair. Do not strip arbitrary XData or XRecord payloads.
				if (builder is DWG.DwgDocumentBuilder && builder.Version >= ACadVersion.AC1032
					&& this.CadObject is TextStyle && app.Name == AppId.DefaultName
					&& item.Value.Count == 2 && item.Value[0] is ExtendedDataString family
					&& item.Value[1] is ExtendedDataInteger32)
				{
					family.Value = family.Value.TrimEnd('\0');
				}

				this.CadObject.ExtendedData.Add(app, item.Value);
			}
			else
			{
				builder.Notify($"AppId in extended data with handle {item.Key} not found", NotificationType.Warning);
			}
		}

		foreach (var item in this.EDataTemplateByAppName)
		{
			if (builder.TryGetTableEntry(item.Key, out AppId app))
			{
				this.CadObject.ExtendedData.Add(app, item.Value);
			}
			else
			{
				builder.Notify($"AppId in extended data with handle {item.Key} not found", NotificationType.Warning);
			}
		}
	}

	protected IEnumerable<T> getEntitiesCollection<T>(CadDocumentBuilder builder, ulong firstHandle, ulong endHandle)
		where T : Entity
	{
		CadEntityTemplate template = builder.GetObjectTemplate<CadEntityTemplate>(firstHandle);

		if (template == null)
		{
			builder.Notify($"Leading entity with handle {firstHandle} not found.", NotificationType.Warning);
			template = builder.GetObjectTemplate<CadEntityTemplate>(endHandle);
		}

		while (template != null)
		{
			yield return (T)template.CadObject;

			if (template.CadObject.Handle == endHandle)
			{
				break;
			}

			if (template.NextEntity.HasValue)
			{
				template = builder.GetObjectTemplate<CadEntityTemplate>(template.NextEntity.Value);
			}
			else
			{
				template = builder.GetObjectTemplate<CadEntityTemplate>(template.CadObject.Handle + 1);
			}
		}
	}

	protected bool getTableReference<T>(CadDocumentBuilder builder, ulong? handle, string name, out T reference)
		where T : TableEntry
	{
		if (builder.TryGetCadObject<T>(handle, out reference) || builder.TryGetTableEntry<T>(name, out reference))
		{
			return true;
		}
		else
		{
			if (!string.IsNullOrEmpty(name) || (handle.HasValue && handle.Value != 0))
			{
				builder.Notify($"{typeof(T).FullName} table reference with handle: {handle} | name: {name} not found for {this.CadObject.GetType().FullName} with handle {this.CadObject.Handle}", NotificationType.Warning);
			}

			return false;
		}
	}
}