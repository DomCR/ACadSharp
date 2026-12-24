using ACadSharp.Attributes;
using ACadSharp.Classes;
using System.Collections.Generic;

namespace ACadSharp.Objects;

/// <summary>
/// Cell styles stored in a table style's DWG extension dictionary.
/// </summary>
[DxfName(DxfFileToken.ObjectCellStyleMap)]
[DxfSubClass(DxfSubclassMarker.CellStyleMap)]
internal sealed class CellStyleMap : NonGraphicalObject, IDxfClassDefined
{
	public override string ObjectName => DxfFileToken.ObjectCellStyleMap;
	public override ObjectType ObjectType => ObjectType.UNLISTED;
	public override string SubclassMarker => DxfSubclassMarker.CellStyleMap;

	public List<TableStyle.CellStyle> Styles { get; private set; } = new();

	public override CadObject Clone()
	{
		var copy = (CellStyleMap)base.Clone();
		copy.Styles = new();
		foreach (var style in this.Styles)
		{
			var item = style.Clone();
			item.Owner = copy;
			copy.Styles.Add(item);
		}
		return copy;
	}

	public DxfClass GetDxfClass() => new DxfClass
	{
		CppClassName = DxfSubclassMarker.CellStyleMap,
		DxfName = DxfFileToken.ObjectCellStyleMap,
		DwgVersion = ACadVersion.AC1021,
		ItemClassId = 499,
		MaintenanceVersion = 25,
		ProxyFlags = ProxyFlags.CloningAllowed | ProxyFlags.DisablesProxyWarningDialog
	};
}
