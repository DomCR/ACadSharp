using ACadSharp.IO.DWG;
using ACadSharp.Objects;
using System.Collections.Generic;

namespace ACadSharp.IO.Templates;

internal class CadDictionaryTemplate : CadTemplate<CadDictionary>, ICadDictionaryTemplate
{
	public Dictionary<string, ulong?> Entries { get; set; } = new Dictionary<string, ulong?>();

	public CadDictionaryTemplate() : base(new CadDictionary())
	{
	}

	public CadDictionaryTemplate(CadDictionary dictionary) : base(dictionary)
	{
	}

	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);

		// Older DWGs may also have owner 0 on ACAD_GROUP and ACAD_MLINESTYLE.
		// Prefer the named objects dictionary identified by the header, regardless of read order.
		if (builder.DocumentToBuild.RootDictionary == null)
		{
			bool isRoot = this.OwnerHandle == 0;
			if (builder is DwgDocumentBuilder dwg &&
				builder.TryGetCadObject(dwg.HeaderHandles.DICTIONARY_NAMED_OBJECTS, out CadDictionary namedObjects))
			{
				isRoot = this.CadObject == namedObjects;
			}

			if (isRoot)
			{
				builder.DocumentToBuild.RootDictionary = this.CadObject;
			}
		}

		foreach (var item in this.Entries)
		{
			if (builder.TryGetCadObject(item.Value, out NonGraphicalObject entry))
			{
				//This section basically sets the key and name to the same value to make sure that the
				//different collections and dictionaries work properly.
				//For some collections like Scales there are some cases where the key doesn't match the name
				//but regarding changing the key doesn't seem to take an effect on it.
				if (string.IsNullOrEmpty(entry.Name))
				{
					entry.Name = item.Key;
				}

				try
				{
					this.CadObject.Add(entry.Name, entry);
				}
				catch (System.Exception ex)
				{
					builder.Notify($"Error when trying to add the entry {entry.Name} to {this.CadObject.Name}|{this.CadObject.Handle}", NotificationType.Error, ex);
				}
			}
			else
			{
				builder.Notify($"Entry not found {item.Key}|{item.Value} for dictionary {this.CadObject.Name}|{this.CadObject.Handle}", NotificationType.Warning);
			}
		}
	}
}