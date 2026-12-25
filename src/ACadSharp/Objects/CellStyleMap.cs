using ACadSharp.Attributes;
using ACadSharp.Classes;
using CSUtilities.Collections.Generic;

namespace ACadSharp.Objects;

/// <summary>Named cell styles stored in a table style's extension dictionary.</summary>
[DxfName(DxfFileToken.ObjectCellStyleMap)]
[DxfSubClass(DxfSubclassMarker.CellStyleMap)]
public class CellStyleMap : NonGraphicalObject, IDxfClassDefined
{
	public ObservableList<TableStyle.CellStyle> CellStyles { get; private set; }
	public override string ObjectName => DxfFileToken.ObjectCellStyleMap;
	public override string SubclassMarker => DxfSubclassMarker.CellStyleMap;
	public override ObjectType ObjectType => ObjectType.UNLISTED;

	public CellStyleMap() { this.initialize(); }

	private void initialize()
	{
		this.CellStyles = new ObservableList<TableStyle.CellStyle>();
		this.CellStyles.OnBeforeAdd += (_, e) =>
		{
			if (e.Item.Owner != null) throw new System.ArgumentException("Cell style already has an owner.");
			e.Item.Owner = this;
		};
		this.CellStyles.OnRemove += (_, e) => e.Item.Owner = null;
	}

	public override CadObject Clone()
	{
		var clone = (CellStyleMap)base.Clone();
		clone.initialize();
		foreach (var style in this.CellStyles) clone.CellStyles.Add(style.Clone());
		return clone;
	}

	internal override void UnassignDocument()
	{
		base.UnassignDocument();
		foreach (var style in this.CellStyles) { style.Owner = null; style.Owner = this; }
	}

	public DxfClass GetDxfClass() => new DxfClass
	{
		CppClassName = DxfSubclassMarker.CellStyleMap, DxfName = DxfFileToken.ObjectCellStyleMap,
		DwgVersion = ACadVersion.AC1021, MaintenanceVersion = 25, ItemClassId = 499,
		ProxyFlags = ProxyFlags.CloningAllowed | ProxyFlags.DisablesProxyWarningDialog,
	};
}
