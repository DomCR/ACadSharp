using ACadSharp.Objects;
using ACadSharp.Objects.AEC;
using ACadSharp.Objects.Evaluations;
using CSMath;
using CSUtilities.Converters;
using CSUtilities.IO;
using CSUtilities.Text;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ACadSharp.IO.DWG;

internal partial class DwgObjectWriter : DwgSectionIO
{
	private void addObjectsToWriter(IEnumerable<NonGraphicalObject> entries)
	{
		foreach (NonGraphicalObject e in entries)
		{
			this.enqueueValidObject(e);
		}
	}

	private readonly HashSet<ulong> _warnedProxyHandles = new();

	private bool skipEntry(NonGraphicalObject entry)
	{
		return this.skipEntry(entry, out _);
	}

	private bool skipEntry(NonGraphicalObject entry, out bool notify)
	{
		if (this.R2007Plus && entry is XRecord legacy
			&& legacy.Entries.Count(e => e.Code == 102) == 1
			&& legacy.Entries.Any(e => e.Code == 102 && e.Value as string == "ACAD_ROUNDTRIP_PRE2007_TABLESTYLE"))
		{
			notify = false;
			return true;
		}
		if (entry is CellStyleMap && entry.Owner is CadDictionary dictionary && dictionary.Owner is TableStyle)
		{
			notify = false;
			return true;
		}
		if (!entry.IsValid(CadFileFormat.DWG, this._version))
		{
			notify = false;
			this.notify($"Invalid object {entry.GetType().FullName} with handle {entry.Handle}", NotificationType.Warning);
			return false;
		}

		notify = true;
		switch (entry)
		{
			case EvaluationGraph when !this.WriteDynamicParameters:
			case BlockRepresentationData when !this.WriteDynamicParameters:
			case DynamicBlockPurgePreventer when !this.WriteDynamicParameters:
			case XRecord when !this.WriteXRecords:
				notify = false;
				return true;
			case AecWallStyle:
			case AecCleanupGroup:
			case AecBinRecord:
			case UnknownNonGraphicalObject:
				return true;
			case ProxyObject proxy:
				notify = false;
				if (this._warnedProxyHandles.Add(proxy.Handle))
					this.notify($"Proxy object {proxy.DxfClass?.DxfName ?? proxy.ObjectName} with handle {proxy.Handle:X} is omitted because DWG proxy payload writing is unsupported.", NotificationType.Warning);
				return true;
		}

		return false;
	}

	private void write4x3Matrix(Matrix4 matrix)
	{
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				this._writer.WriteBitDouble(matrix[i, j]);
			}
		}
	}

	private void writeAcdbPlaceHolder(AcdbPlaceHolder acdbPlaceHolder)
	{
	}

	private void writeAnnotScaleObjectContextData(AnnotScaleObjectContextData annotScaleObjectContextData)
	{
		this.writeObjectContextData(annotScaleObjectContextData);

		this._writer.HandleReference(DwgReferenceType.HardPointer, annotScaleObjectContextData.Scale);
	}

	private void writeBlock1PtParameter(Block1PtParameter parameter)
	{
		this.writeBlockParameter(parameter);

		this._writer.Write3BitDouble(parameter.Location);

		this.writeEvalParameterProperty(parameter.DisplacementX);
		this.writeEvalParameterProperty(parameter.DisplacementY);

		this._writer.WriteBitLong((int)parameter.GripId);
	}

	private void writeBlock2PtParameter(Block2PtParameter parameter)
	{
		this.writeBlockParameter(parameter);

		this._writer.Write3BitDouble(parameter.FirstPoint);
		this._writer.Write3BitDouble(parameter.SecondPoint);

		this.writeEvalParameterProperty(parameter.FirstPointDisplacementX);
		this.writeEvalParameterProperty(parameter.FirstPointDisplacementY);
		this.writeEvalParameterProperty(parameter.SecondPointDisplacementX);
		this.writeEvalParameterProperty(parameter.SecondPointDisplacementY);

		foreach (var id in parameter.GripIds)
		{
			this._writer.WriteBitLong((int)id);
		}

		this._writer.WriteBitShort((short)parameter.BaseLocation);
	}

	private void writeBlockAction(BlockAction action)
	{
		this.writeBlockElement(action);

		this._writer.Write3BitDouble(action.LabelPosition);

		this._writer.WriteBitLong(action.Entities.Count);
		foreach (Entities.Entity entity in action.Entities)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, entity);
		}

		this._writer.WriteBitLong(action.ParametersIds.Count);
		foreach (int id in action.ParametersIds)
		{
			this._writer.WriteBitLong(id);
		}
	}

	private void writeBlockActionBasePt(BlockActionBasePt action)
	{
		this.writeBlockAction(action);

		this._writer.Write3BitDouble(action.BasePoint);

		this.writeEvalConnection(action.UpdateBaseXConnection);
		this.writeEvalConnection(action.UpdateBaseYConnection);

		this._writer.WriteBit(action.Value280);
		this._writer.Write3BitDouble(action.Value1012);
	}

	private void writeBlockAlignmentGrip(BlockAlignmentGrip grip)
	{
		this.writeBlockGrip(grip);
		this._writer.WriteBitDouble(grip.AlignmentX);
		this._writer.WriteBitDouble(grip.AlignmentY);
		this._writer.WriteBitDouble(grip.AlignmentZ);
	}

	private void writeBlockAlignmentParameter(BlockAlignmentParameter parameter)
	{
		this.writeBlock2PtParameter(parameter);

		this._writer.WriteBit(parameter.IsPerpendicular);
	}

	private void writeBlockArrayAction(BlockArrayAction action)
	{
		this.writeBlockAction(action);

		this.writeEvalConnection(action.BaseConnection);
		this.writeEvalConnection(action.EndConnection);
		this.writeEvalConnection(action.UpdatedBaseConnection);
		this.writeEvalConnection(action.UpdatedEndConnection);

		this._writer.WriteBitDouble(action.RowOffset);
		this._writer.WriteBitDouble(action.ColumnOffset);
	}

	private void writeBlockBasePointParameter(BlockBasePointParameter parameter)
	{
		this.writeBlock1PtParameter(parameter);

		this._writer.Write3BitDouble(parameter.Point1011);
		this._writer.Write3BitDouble(parameter.Point1012);
	}

	private void writeBlockElement(BlockElement parameter)
	{
		this.writeEvaluationExpression(parameter);

		this._writer.WriteVariableText(parameter.ElementName);
		this._writer.WriteBitLong(parameter.Value98);
		this._writer.WriteBitLong(parameter.Value99);
		this._writer.WriteBitLong(parameter.Value1071);
	}

	private void writeBlockFlipAction(BlockFlipAction action)
	{
		this.writeBlockAction(action);

		this.writeEvalConnection(action.FlipConnection);
		this.writeEvalConnection(action.UpdatedFlipConnection);
		this.writeEvalConnection(action.UpdatedBaseConnection);
		this.writeEvalConnection(action.UpdatedEndConnection);
	}

	private void writeBlockFlipGrip(BlockFlipGrip grip)
	{
		this.writeBlockGrip(grip);

		this._writer.WriteBitLong(grip.FlipExpressionId);

		this._writer.WriteBitDouble(grip.DirectionX);
		this._writer.WriteBitDouble(grip.DirectionY);
		this._writer.WriteBitDouble(grip.DirectionZ);
	}

	private void writeBlockFlipParameter(BlockFlipParameter parameter)
	{
		this.writeBlock2PtParameter(parameter);

		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
		this._writer.WriteVariableText(parameter.BaseStateName);
		this._writer.WriteVariableText(parameter.FlippedStateName);

		this._writer.Write3BitDouble(parameter.LabelPosition);

		this.writeEvalConnection(parameter.UpdatedFlipConnection);
	}

	private void writeBlockGrip(BlockGrip grip)
	{
		this.writeBlockElement(grip);

		this._writer.WriteBitLong(grip.ExpressionId1);
		this._writer.WriteBitLong(grip.ExpressionId2);

		this._writer.Write3BitDouble(grip.Location);

		this._writer.WriteBit(grip.Cycling);
		this._writer.WriteBitLong(grip.Value93);
	}

	private void writeBlockGripLocationComponent(BlockGripLocationComponent grip)
	{
		this.writeEvaluationExpression(grip);

		this.writeEvalConnection(grip.Connection);
	}

	private void writeBlockLinearGrip(BlockLinearGrip grip)
	{
		this.writeBlockGrip(grip);

		this._writer.WriteBitDouble(grip.DistanceX);
		this._writer.WriteBitDouble(grip.DistanceY);
		this._writer.WriteBitDouble(grip.DistanceZ);
	}

	private void writeBlockLinearParameter(BlockLinearParameter parameter)
	{
		this.writeBlock2PtParameter(parameter);

		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
		this._writer.WriteBitDouble(parameter.LabelOffset);

		this.writeParameterValueSet(parameter.ValueSet);
	}

	private void writeBlockLookupAction(BlockLookupAction lookupAction)
	{
		this.writeBlockAction(lookupAction);

		int nrows = lookupAction.Columns.FirstOrDefault()?.Rows.Count ?? 0;
		int ncols = lookupAction.Columns.Count;

		this._writer.WriteBitLong(nrows);
		this._writer.WriteBitLong(ncols);

		for (int i = 0; i < nrows; i++)
		{
			for (int j = 0; j < ncols; j++)
			{
				this._writer.WriteVariableText(lookupAction.Columns[j].Rows[i]);
			}
		}

		foreach (var column in lookupAction.Columns)
		{
			this.writeLookupActionColumn(column);
		}

		this._writer.WriteBit(lookupAction.UnknownFlag);
	}

	private void writeBlockLookupParameter(BlockLookupParameter parameter)
	{
		this.writeBlock1PtParameter(parameter);

		this._writer.WriteBitLong(parameter.ActionId);
		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
	}

	private void writeBlockMoveAction(BlockMoveAction action)
	{
		this.writeBlockAction(action);

		this.writeEvalConnection(action.XDeltaConnection);
		this.writeEvalConnection(action.YDeltaConnection);

		this._writer.WriteBitDouble(action.DistanceMultiplier);
		this._writer.WriteBitDouble(action.AngleOffset);
		this._writer.WriteByte(action.UnknownFlag);
	}

	private void writeBlockParameter(BlockParameter parameter)
	{
		this.writeBlockElement(parameter);

		this._writer.WriteBit(parameter.ShowProperties);
		this._writer.WriteBit(parameter.ChainActions);
	}

	private void writeBlockPointParameter(BlockPointParameter parameter)
	{
		this.writeBlock1PtParameter(parameter);

		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
		this._writer.Write3BitDouble(parameter.LabelPosition);
	}

	private void writeBlockPolarParameter(BlockPolarParameter parameter)
	{
		this.writeBlock2PtParameter(parameter);

		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
		this._writer.WriteVariableText(parameter.AngleName);
		this._writer.WriteVariableText(parameter.AngleDescription);
		this._writer.WriteBitDouble(parameter.LabelOffset);

		this.writeParameterValueSet(parameter.DistanceValueSet);
		this.writeParameterValueSet(parameter.AngleValueSet);
	}

	private void writeBlockPolarStretchAction(BlockPolarStretchAction action)
	{
		this.writeBlockAction(action);

		this.writeEvalConnection(action.BaseXDeltaConnection);
		this.writeEvalConnection(action.BaseYDeltaConnection);
		this.writeEvalConnection(action.BaseConnection);
		this.writeEvalConnection(action.EndConnection);
		this.writeEvalConnection(action.UpdatedBaseConnection);
		this.writeEvalConnection(action.UpdatedEndConnection);

		this._writer.WriteBitLong(action.Boundary.Count);
		foreach (XY pt in action.Boundary)
		{
			this._writer.Write2RawDouble(pt);
		}

		this._writer.WriteBitLong(action.RotateBindings.Count);
		foreach (var rbind in action.RotateBindings)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, rbind);
		}

		this._writer.WriteBitLong(action.StretchBindings.Count);
		foreach (StretchEntityBind sbind in action.StretchBindings)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, sbind.Entity);

			this._writer.WriteBitLong(sbind.PointIndexes.Count);
			foreach (int index in sbind.PointIndexes)
			{
				this._writer.WriteBitLong(index);
			}
		}

		this._writer.WriteBitLong(action.StretchNodes.Count);
		foreach (StretchNode node in action.StretchNodes)
		{
			this._writer.WriteBitLong(node.NodeId);

			this._writer.WriteBitLong(node.PointIndexes.Count);
			foreach (int index in node.PointIndexes)
			{
				this._writer.WriteBitLong(index);
			}
		}

		this._writer.WriteBitDouble(action.DistanceMultiplier);
		this._writer.WriteBitDouble(action.AngleOffset);

		//unknown
		this._writer.WriteBitLong(0);
	}

	private void writeBlockReferenceObjectContextData(BlockReferenceObjectContextData contextData)
	{
		this.writeAnnotScaleObjectContextData(contextData);

		this._writer.WriteBitDouble(contextData.Rotation);
		this._writer.Write3BitDouble(contextData.InsertionPoint);
		this._writer.WriteBitDouble(contextData.XScale);
		this._writer.WriteBitDouble(contextData.YScale);
		this._writer.WriteBitDouble(contextData.ZScale);
	}

	private void writeBlockRepresentationData(BlockRepresentationData representation)
	{
		this._writer.WriteBitShort(representation.Version);
		this._writer.HandleReference(DwgReferenceType.HardOwnership, representation.Block);
	}

	private void writeBlockRotationAction(BlockRotationAction action)
	{
		this.writeBlockActionBasePt(action);

		this.writeEvalConnection(action.AngleDeltaConnection);
	}

	private void writeBlockRotationParameter(BlockRotationParameter parameter)
	{
		this.writeBlock2PtParameter(parameter);

		this._writer.Write3BitDouble(parameter.Point);
		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
		this._writer.WriteBitDouble(parameter.LabelOffset);

		this.writeParameterValueSet(parameter.ValueSet);
	}

	private void writeBlockScaleAction(BlockScaleAction action)
	{
		this.writeBlockActionBasePt(action);

		this.writeEvalConnection(action.ScaleConnection);
		this.writeEvalConnection(action.XScaleConnection);
		this.writeEvalConnection(action.YScaleConnection);

		this._writer.WriteByte(action.ScaleType);
	}

	private void writeBlockStretchAction(BlockStretchAction stretchAction)
	{
		this.writeBlockAction(stretchAction);

		this.writeEvalConnection(stretchAction.EndXDeltaConnection);
		this.writeEvalConnection(stretchAction.EndYDeltaConnection);

		this._writer.WriteBitLong(stretchAction.Boundary.Count);
		foreach (XY pt in stretchAction.Boundary)
		{
			this._writer.Write2RawDouble(pt);
		}

		this._writer.WriteBitLong(stretchAction.StretchBindings.Count);
		foreach (StretchEntityBind bind in stretchAction.StretchBindings)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, bind.Entity);
			this._writer.WriteBitLong(bind.PointIndexes.Count);
			foreach (int ptIndex in bind.PointIndexes)
			{
				this._writer.WriteBitLong(ptIndex);
			}
		}

		this._writer.WriteBitLong(stretchAction.StretchNodes.Count);
		foreach (StretchNode stretchNode in stretchAction.StretchNodes)
		{
			this._writer.WriteBitLong(stretchNode.NodeId);
			this._writer.WriteBitLong(stretchNode.PointIndexes.Count);
			foreach (int ptIndex in stretchNode.PointIndexes)
			{
				this._writer.WriteBitLong(ptIndex);
			}
		}

		this._writer.WriteBitDouble(stretchAction.DistanceMultiplier);
		this._writer.WriteBitDouble(stretchAction.AngleOffset);
		this._writer.WriteByte(stretchAction.UnknownFlag);
	}

	private void writeBlockVisibilityParameter(BlockVisibilityParameter parameter)
	{
		this.writeBlock1PtParameter(parameter);

		this._writer.WriteBit(parameter.ChainActions);
		this._writer.WriteVariableText(parameter.Label);
		this._writer.WriteVariableText(parameter.Description);
		this._writer.WriteBit(parameter.Value91);

		this._writer.WriteBitLong(parameter.Entities.Count);
		foreach (Entities.Entity e in parameter.Entities)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, e);
		}

		this._writer.WriteBitLong(parameter.States.Count);
		foreach (var state in parameter.States.Values)
		{
			this.writeState(state);
		}
	}

	private void writeBlockXYParameter(BlockXYParameter parameter)
	{
		this.writeBlock2PtParameter(parameter);

		this._writer.WriteVariableText(parameter.LabelY);
		this._writer.WriteVariableText(parameter.LabelX);
		this._writer.WriteVariableText(parameter.DescriptionY);
		this._writer.WriteVariableText(parameter.DescriptionX);
		this._writer.WriteBitDouble(parameter.LabelOffsetX);
		this._writer.WriteBitDouble(parameter.LabelOffsetY);

		this.writeParameterValueSet(parameter.ValueSetX);
		this.writeParameterValueSet(parameter.ValueSetY);
	}

	private void writeBookColor(BookColor color)
	{
		this._writer.WriteBitShort(0);

		if (this.R2004Plus)
		{
			byte[] arr = new byte[]
			{
				color.Color.B,
				color.Color.G,
				color.Color.R,
				0b11000010
			};

			uint rgb = LittleEndianConverter.Instance.ToUInt32(arr);

			this._writer.WriteBitLong((int)rgb);

			byte flags = 0;
			if (!string.IsNullOrEmpty(color.Name))
			{
				flags = (byte)(flags | 1u);
			}

			if (!string.IsNullOrEmpty(color.BookName))
			{
				flags = (byte)(flags | 2u);
			}

			this._writer.WriteByte(flags);
			if (!string.IsNullOrEmpty(color.ColorName))
			{
				this._writer.WriteVariableText(color.ColorName);
			}

			if (!string.IsNullOrEmpty(color.BookName))
			{
				this._writer.WriteVariableText(color.BookName);
			}
		}
	}

	private void writeBorder(TableStyle.CellBorder border)
	{
		if (!border.ApplyBorder)
		{
			return;
		}

		//BL 95 Edge flags
		this._writer.WriteBitLong((int)border.EdgeFlags);
		//BL 90 Border property override flags
		this._writer.WriteBitLong((int)border.PropertyOverrideFlags);
		//BL 91 Border type
		this._writer.WriteBitLong((int)border.Type);
		//TC 62 Color
		this._writer.WriteCmColor(border.Color, this.R2004Pre);
		//BL 92 Line weight
		this._writer.WriteBitLong((int)border.LineWeight);
		//H 40 Line type (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, border.LineType);
		//BL 93 Invisibility: 1 = invisible, 0 = visible.
		this._writer.WriteBitLong(border.IsInvisible ? 1 : 0);
		//BD 40 Double line spacing
		this._writer.WriteBitDouble(border.DoubleLineSpacing);
	}

	private void writeBorderStyle(TableStyle.CellBorder border)
	{
		//Line weight BS 274-279
		this._writer.WriteBitShort((short)border.LineWeight);
		//Visible B 284-289 0 = invisible, 1 = visible
		this._writer.WriteBit(!border.IsInvisible);
		//Border color CMC 64-69
		this._writer.WriteCmColor(border.Color, this.R2004Pre);
	}

	private void writeCadDictionaryWithDefault(CadDictionaryWithDefault dictionary)
	{
		this.writeDictionary(dictionary);

		//H 7 Default entry (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, dictionary.DefaultEntry);
	}

	private void writeCadValue(CadValue value)
	{
		//R2007+:
		if (this.R2007Plus)
		{
			//Flags BL 93 Flags & 0x01 => type is kGeneral
			this._writer.WriteBitLong(value.Flags);
		}

		//Common:
		//Data type BL 90
		this._writer.WriteBitLong((int)value.ValueType);
		if (!this.R2007Plus || !value.IsEmpty)
		{
			//Varies by type: Not present in case bit 1 in Flags is set
			switch (value.ValueType)
			{
				case CadValueType.Unknown:
					this._writer.WriteBitLong(0);
					break;
				case CadValueType.Long:
					this._writer.WriteBitLong((int)value.Value);
					break;
				case CadValueType.Double:
					this._writer.WriteBitDouble((double)value.Value);
					break;
				case CadValueType.General:
				case CadValueType.String:
					this.writeStringCadValue((string)value.Value);
					break;
				case CadValueType.Date:
					this.writeDateCadValue((DateTime?)value.Value);
					break;
				case CadValueType.Point2D:
					this.writeCadValueXY((XY?)value.Value);
					break;
				case CadValueType.Point3D:
					this.writeCadValueXYZ((XYZ?)value.Value);
					break;
				case CadValueType.Handle:
					this._writer.HandleReference(DwgReferenceType.SoftPointer, value.Value as IHandledCadObject);
					break;
				case CadValueType.Buffer:
				case CadValueType.ResultBuffer:
				default:
					throw new NotImplementedException();
			}
		}

		//R2007+:
		if (this.R2007Plus)
		{
			//Unit type BL 94 0 = no units, 1 = distance, 2 = angle, 4 = area, 8 = volume
			this._writer.WriteBitLong((int)value.Units);
			//Format String TV 300
			this._writer.WriteVariableText(value.Format);
			//Value String TV 302
			this._writer.WriteVariableText(value.FormattedValue);
		}
	}

	private void writeCadValueXY(XY? xy)
	{
		if (xy.HasValue)
		{
			this._writer.WriteBitLong(16);
			this._writer.Write2RawDouble(xy.Value);
		}
		else
		{
			this._writer.WriteBitLong(0);
		}
	}

	private void writeCadValueXYZ(XYZ? xyz)
	{
		if (xyz.HasValue)
		{
			this._writer.WriteBitLong(24);
			this._writer.WriteRawDouble(xyz.Value.X);
			this._writer.WriteRawDouble(xyz.Value.Y);
			this._writer.WriteRawDouble(xyz.Value.Z);
		}
		else
		{
			this._writer.WriteBitLong(0);
		}
	}

	private void writeCellContentFormat(TableStyle.ContentFormat format)
	{
		//20.4.101.3 Content format

		//BL 90 Property override flags
		this._writer.WriteBitLong((int)format.PropertyOverrideFlags);
		//BL 91 Property flags. Contains property bit values for property Auto Scale only
		this._writer.WriteBitLong(format.PropertyFlags);
		//BL 92 Value data type, see also paragraph 20.4.98.
		this._writer.WriteBitLong(format.ValueDataType);
		//BL 93 Value unit type, see also paragraph 20.4.98.
		this._writer.WriteBitLong(format.ValueUnitType);
		//TV 300 Value format string
		this._writer.WriteVariableText(format.ValueFormatString);
		//BD 40 Rotation
		this._writer.WriteBitDouble(format.Rotation);
		//BD 140 Block scale
		this._writer.WriteBitDouble(format.Scale);
		//BL  94 Cell alignment
		this._writer.WriteBitLong(format.Alignment);
		//TC 62 Content color
		this._writer.WriteCmColor(format.Color, this.R2004Pre);
		//H 340 Text style handle (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, format.TextStyle);
		//BD 144 Text height
		this._writer.WriteBitDouble(format.TextHeight);
	}

	private void writeCellStyle(TableStyle.CellStyle cellStyle)
	{
		//BL 90 Cell style type
		this._writer.WriteBitLong((int)cellStyle.Type);

		//BS 170 Data flags, 0 = no data, 1 = data is present
		this._writer.WriteBitShort((short)(cellStyle.HasData ? 1 : 0));
		//If data is present
		if (!cellStyle.HasData)
		{
			return;
		}

		//BL 91 Property override flags. The definition is the same as the content format
		//propery override flags, see paragraph 20.4.101.3.
		this._writer.WriteBitLong((int)cellStyle.PropertyOverrideFlags);
		//BL  92 Merge flags, but may only for bits 0x8000 and 0x10000.
		this._writer.WriteBitLong((int)cellStyle.TableCellStylePropertyFlags);
		//TC 62 Background color
		this._writer.WriteCmColor(cellStyle.BackgroundColor, this.R2004Pre);

		//BL 93 Content layout flags
		this._writer.WriteBitLong((int)cellStyle.ContentLayoutFlags);

		//Content format fields (see paragraph 20.4.101.3)
		this.writeCellContentFormat(cellStyle);

		//BS 171 Margin override flags, bit 1 is set if margin overrides are present
		//If margin overrides are present
		this._writer.WriteBitShort((short)cellStyle.MarginOverrideFlags);
		if (cellStyle.MarginOverrideFlags.HasFlag(TableStyle.MarginFlags.Override))
		{
			//BD 40 Vertical margin
			this._writer.WriteBitDouble(cellStyle.VerticalMargin);
			//BD 40 Horizontal margin
			this._writer.WriteBitDouble(cellStyle.HorizontalMargin);
			//BD 40 Bottom margin
			this._writer.WriteBitDouble(cellStyle.BottomMargin);
			//BD 40 Right margin
			this._writer.WriteBitDouble(cellStyle.RightMargin);
			//BD 40 Margin horizontal spacing
			this._writer.WriteBitDouble(cellStyle.MarginHorizontalSpacing);
			//BD 40 Margin vertical spacing
			this._writer.WriteBitDouble(cellStyle.MarginVerticalSpacing);
		}

		//BL 94 Number of borders present (0-6)
		int nborders = 0;
		if (cellStyle.TopBorder.ApplyBorder)
		{
			nborders++;
		}
		if (cellStyle.RightBorder.ApplyBorder)
		{
			nborders++;
		}
		if (cellStyle.BottomBorder.ApplyBorder)
		{
			nborders++;
		}
		if (cellStyle.LeftBorder.ApplyBorder)
		{
			nborders++;
		}
		if (cellStyle.VerticalInsideBorder.ApplyBorder)
		{
			nborders++;
		}
		if (cellStyle.HorizontalInsideBorder.ApplyBorder)
		{
			nborders++;
		}

		this._writer.WriteBitLong(nborders);
		this.writeBorder(cellStyle.TopBorder);
		this.writeBorder(cellStyle.RightBorder);
		this.writeBorder(cellStyle.BottomBorder);
		this.writeBorder(cellStyle.LeftBorder);
		this.writeBorder(cellStyle.VerticalInsideBorder);
		this.writeBorder(cellStyle.HorizontalInsideBorder);
	}

	private void writeCellStyleWithId(TableStyle.CellStyle cellStyle)
	{
		writeCellStyle(cellStyle);

		//BL - Cell style ID, 1 = title, 2 = header, 3 = data, 4 = table (new in R24).
		//The cell style ID is used by cells, columns, rows to reference a cell style in the
		//table’s table style.Custom cell style ID’s are numbered starting at 101.
		this._writer.WriteBitLong(cellStyle.Id);
		//BL - Cell style class, 1= data, 2 = label. The default value is label.
		this._writer.WriteBitLong((int)cellStyle.StyleClass);
		//TV - Cell style name
		this._writer.WriteVariableText(cellStyle.Name);
	}

	private void writeDateCadValue(System.DateTime? date)
	{
		if (date.HasValue)
		{
			byte[] array;
			if (this.R2007Plus)
			{
				array = CadUtils.ToSystemTime(date.Value);
			}
			else
			{
				long seconds = (long)(date.Value.ToUniversalTime() - new System.DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;

				int high = (int)(seconds >> 32);
				int low = (int)seconds;

				array = new byte[8];

				byte[] highBytes = BigEndianConverter.Instance.GetBytes(high);
				byte[] lowBytes = BigEndianConverter.Instance.GetBytes(low);

				Buffer.BlockCopy(highBytes, 0, array, 0, 4);
				Buffer.BlockCopy(lowBytes, 0, array, 4, 4);
			}

			this._writer.WriteBitLong(array.Length);
			this._writer.WriteBytes(array);
		}
		else
		{
			this._writer.WriteBitLong(0);
		}
	}

	private void writeDictionary(CadDictionary dictionary)
	{
		//Common:
		//Numitems L number of dictionary items
		List<NonGraphicalObject> entries = new List<NonGraphicalObject>();
		List<(string, ulong)> handleNamePair = new();
		// EntryHandles and EntryNames build a new array on every access: read them once
		ulong[] entryHandles = dictionary.EntryHandles;
		string[] entryNames = dictionary.EntryNames;
		for (int i = 0; i < entryHandles.Length; i++)
		{
			var handle = entryHandles[i];
			var name = entryNames[i];
			var item = dictionary.GetEntry<NonGraphicalObject>(name);

			if (this.skipEntry(item))
			{
				continue;
			}

			entries.Add(item);
			handleNamePair.Add((name, handle));
		}

		this._writer.WriteBitLong(entries.Count);

		//R14 Only:
		if (this._version == ACadVersion.AC1014)
		{
			//Unknown R14 RC Unknown R14 byte, has always been 0
			this._writer.WriteByte(0);
		}

		//R2000 +:
		if (this.R2000Plus)
		{
			//Cloning flag BS 281
			this._writer.WriteBitShort((short)dictionary.ClonningFlags);
			this._writer.WriteByte((byte)(dictionary.HardOwnerFlag ? 1u : 0u));
		}

		//Common:
		foreach (var item in handleNamePair)
		{
			this._writer.WriteVariableText(item.Item1);
			this._writer.HandleReference(DwgReferenceType.SoftOwnership, item.Item2);
		}

		this.addObjectsToWriter(entries);
	}

	private void writeDictionaryVariable(DictionaryVariable dictionaryVariable)
	{
		//Intval RC an integer value
		this._writer.WriteByte(0);

		//BS a string
		this._writer.WriteVariableText(dictionaryVariable.Value);
	}

	private void writeDimensionAssociation(DimensionAssociation association)
	{
		this._writer.HandleReference(DwgReferenceType.SoftPointer, association.Dimension);

		//90
		this._writer.WriteBitLong((int)association.AssociativityFlags);
		//70
		this._writer.WriteBit(association.IsTransSpace);
		//71
		this._writer.WriteByte((byte)association.RotatedDimensionType);

		if (association.AssociativityFlags.HasFlag(AssociativityFlags.FirstPointReference))
		{
			this.writeOsnapPointRef(association.FirstPointRef);
		}

		if (association.AssociativityFlags.HasFlag(AssociativityFlags.SecondPointReference))
		{
			this.writeOsnapPointRef(association.SecondPointRef);
		}

		if (association.AssociativityFlags.HasFlag(AssociativityFlags.ThirdPointReference))
		{
			this.writeOsnapPointRef(association.ThirdPointRef);
		}

		if (association.AssociativityFlags.HasFlag(AssociativityFlags.FourthPointReference))
		{
			this.writeOsnapPointRef(association.FourthPointRef);
		}
	}

	private void writeDynamicBlockPurgePreventer(DynamicBlockPurgePreventer purge)
	{
		this._writer.WriteBitShort(purge.Version);
		this._writer.HandleReference(DwgReferenceType.HardPointer, purge.Block);
	}

	private void writeEvalConnection(EvalConnection connection)
	{
		this._writer.WriteBitLong(connection.Id);
		this._writer.WriteVariableText(connection.Name);
	}

	private void writeEvalParameterProperty(EvalParameterProperty property)
	{
		this._writer.WriteBitShort((short)property.Connections.Count);
		foreach (var connection in property.Connections)
		{
			this.writeEvalConnection(connection);
		}
	}

	private void writeEvaluationExpression(EvaluationExpression parameter)
	{
		this._writer.WriteBitLong(parameter.Unknown);

		this._writer.WriteBitLong(parameter.Value98);
		this._writer.WriteBitLong(parameter.Value99);

		if (parameter.EvaluatedValue == null)
		{
			this._writer.WriteBitShort((short)DxfCode.Invalid);
		}
		else
		{
			this._writer.WriteBitShort((short)parameter.EvaluatedValue.Code);

			switch (parameter.EvaluatedValue.GroupCodeValueType)
			{
				case GroupCodeValueType.String:
				case GroupCodeValueType.ExtendedDataString:
					this._writer.WriteVariableText((string)parameter.EvaluatedValue.Value);
					break;
				case GroupCodeValueType.Int16:
				case GroupCodeValueType.ExtendedDataInt16:
					this._writer.WriteBitShort((short)parameter.EvaluatedValue.Value);
					break;
				case GroupCodeValueType.Double:
				case GroupCodeValueType.ExtendedDataDouble:
					this._writer.WriteBitDouble((double)parameter.EvaluatedValue.Value);
					break;
				case GroupCodeValueType.Int32:
				case GroupCodeValueType.Int64:
				case GroupCodeValueType.ExtendedDataInt32:
					this._writer.WriteBitLong((int)parameter.EvaluatedValue.Value);
					break;
				case GroupCodeValueType.Point3D:
					this._writer.Write3BitDouble((XYZ)parameter.EvaluatedValue.Value);
					break;
				default:
					throw new System.NotImplementedException($"[EvaluationExpression] Code not implemented {parameter.EvaluatedValue.GroupCodeValueType}");
			}
		}

		this._writer.WriteBitLong(parameter.Id);
	}

	private void writeEvaluationGraph(EvaluationGraph eval)
	{
		this._writer.WriteBitLong(eval.Value96);
		this._writer.WriteBitLong(eval.Value97);

		var nodesArr = eval.Nodes.ToArray();
		this._writer.WriteBitLong(nodesArr.Length);
		for (int i = 0; i < nodesArr.Length; i++)
		{
			this._writer.WriteBitLong(i);
			this._writer.WriteBitLong((int)nodesArr[i].Flags);
			this._writer.WriteBitLong(nodesArr[i].Id);

			this._writer.HandleReference(DwgReferenceType.HardOwnership, nodesArr[i].Expression);

			this._writer.WriteBitLong(nodesArr[i].Data1);
			this._writer.WriteBitLong(nodesArr[i].Data2);
			this._writer.WriteBitLong(nodesArr[i].Data3);
			this._writer.WriteBitLong(nodesArr[i].Data4);
		}

		var edgesArr = eval.Edges.ToArray();
		this._writer.WriteBitLong(edgesArr.Length);
		for (int i = 0; i < edgesArr.Length; i++)
		{
			this._writer.WriteBitLong(i);
			this._writer.WriteBitLong(edgesArr[i].Flags);
			this._writer.WriteBitLong(edgesArr[i].TrackedCount);

			this._writer.WriteBitLong(edgesArr[i].FromNodeIndex);
			this._writer.WriteBitLong(edgesArr[i].ToNodeIndex);

			this._writer.WriteBitLong(edgesArr[i].Data1);
			this._writer.WriteBitLong(edgesArr[i].Data2);
			this._writer.WriteBitLong(edgesArr[i].Data3);
			this._writer.WriteBitLong(edgesArr[i].Data4);
			this._writer.WriteBitLong(edgesArr[i].Data5);
		}

		this.addObjectsToWriter(eval.Nodes
			.Where(n => n.Expression != null)
			.Select(n => n.Expression));
	}

	private void writeField(Field field)
	{
		//TV 1 Evaluator ID TV 2,3 Field code(in DXF strings longer than 255 characters
		//are written in chunks of 255 characters in one 2 group and one or
		//more 3 groups).
		this._writer.WriteVariableText(field.EvaluatorId);
		this._writer.WriteVariableText(field.FieldCode);

		//BL 90 Number of child fields
		this._writer.WriteBitLong(field.Children.Count);
		foreach (Field f in field.Children)
		{
			//H 360 Child field handle (hard owner)
			this._writer.HandleReference(DwgReferenceType.HardOwnership, f);
		}

		//BL 97 Number of field objects
		this._writer.WriteBitLong(field.CadObjects.Count);
		foreach (var cobj in field.CadObjects)
		{
			//H 331 Field object handle (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, cobj);
		}

		//-R2004
		if (this._version < ACadVersion.AC1021)
		{
			//TV 4 Format string. After R2004 the format became part of the value object.
			this._writer.WriteVariableText(field.FormatString);
		}

		//Common BL 91 Evaluation option flags:
		this._writer.WriteBitLong((int)field.EvaluationOptionFlags);
		//BL 92 Filing option flags:
		this._writer.WriteBitLong((int)field.FilingOptionFlags);
		//BL 96 Evaluation error code
		this._writer.WriteBitLong((int)field.FieldStateFlags);
		//BL 94 Field state flags:
		this._writer.WriteBitLong((int)field.EvaluationStatusFlags);
		//BL 96 Evaluation error code
		this._writer.WriteBitLong(field.EvaluationErrorCode);
		//TV 300 Evaluation error message
		this._writer.WriteVariableText(field.EvaluationErrorMessage);

		//... ... The field value, see paragraph 20.4.99.
		this.writeCadValue(field.Value);

		//TV 301,9 Value string(DXF: written in 255 character chunks)
		this._writer.WriteVariableText(field.FormatString);
		this._writer.WriteBitLong(field.FormatString.Length);
		this._writer.WriteBitLong(field.Values.Count);
		foreach (var value in field.Values)
		{
			//TV 6 Child field key
			this._writer.WriteVariableText(value.Key);
			this.writeCadValue(value.Value);
		}

		foreach (Field c in field.Children)
		{
			this.enqueueValidObject(c);
		}
	}

	private void writeFieldList(FieldList fieldList)
	{
		//BL Number of fields
		this._writer.WriteBitLong(fieldList.Fields.Count);
		//B Unknown
		this._writer.WriteBit(true);
		foreach (Field field in fieldList.Fields)
		{
			//H 330 Field handle (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, field);
		}
	}

	private void writeGeoData(GeoData geodata)
	{
		//BL Object version formats
		this._writer.WriteBitLong((int)geodata.Version);

		//H Soft pointer to host block
		this._writer.HandleReference(DwgReferenceType.SoftPointer, geodata.HostBlock);

		//BS Design coordinate type
		this._writer.WriteBitShort((short)geodata.CoordinatesType);

		switch (geodata.Version)
		{
			case GeoDataVersion.R2009:
				//3BD  Reference point
				this._writer.Write3BitDouble(geodata.ReferencePoint);

				//BL  Units value horizontal
				this._writer.WriteBitLong((int)geodata.HorizontalUnits);

				//3BD  Design point
				this._writer.Write3BitDouble(geodata.DesignPoint);

				//3BD  Obsolete, ODA writes (0, 0, 0)
				this._writer.Write3BitDouble(XYZ.Zero);

				//3BD  Up direction
				this._writer.Write3BitDouble(geodata.UpDirection);

				//BD Angle of north direction (radians, angle measured clockwise from the (0, 1) vector).
				this._writer.WriteBitDouble(Math.PI / 2.0 - geodata.NorthDirection.GetAngle());

				//3BD  Obsolete, ODA writes(1, 1, 1)
				this._writer.Write3BitDouble(new XYZ(1, 1, 1));

				//VT  Coordinate system definition. In AutoCAD 2009 this is a “Well known text” (WKT)string containing a projected coordinate system(PROJCS).
				this._writer.WriteVariableText(geodata.CoordinateSystemDefinition);
				//VT  Geo RSS tag.
				this._writer.WriteVariableText(geodata.GeoRssTag);

				//BD Unit scale factor horizontal
				this._writer.WriteBitDouble(geodata.HorizontalUnitScale);
				geodata.VerticalUnitScale = geodata.HorizontalUnitScale;

				//VT  Obsolete, coordinate system datum name
				this._writer.WriteVariableText(string.Empty);
				//VT  Obsolete: coordinate system WKT
				this._writer.WriteVariableText(string.Empty);
				break;
			case GeoDataVersion.R2010:
			case GeoDataVersion.R2013:
				//3BD  Design point
				this._writer.Write3BitDouble(geodata.DesignPoint);
				//3BD  Reference point
				this._writer.Write3BitDouble(geodata.ReferencePoint);
				//BD  Unit scale factor horizontal
				this._writer.WriteBitDouble(geodata.HorizontalUnitScale);
				//BL  Units value horizontal
				this._writer.WriteBitLong((int)geodata.HorizontalUnits);
				//BD  Unit scale factor vertical
				this._writer.WriteBitDouble(geodata.VerticalUnitScale);
				//BL  Units value vertical
				this._writer.WriteBitLong((int)geodata.HorizontalUnits);
				//3RD  Up direction
				this._writer.Write3BitDouble(geodata.UpDirection);
				//3RD  North direction
				this._writer.Write2RawDouble(geodata.NorthDirection);
				//BL Scale estimation method.
				this._writer.WriteBitLong((int)geodata.ScaleEstimationMethod);
				//BD  User specified scale factor
				this._writer.WriteBitDouble(geodata.UserSpecifiedScaleFactor);
				//B  Do sea level correction
				this._writer.WriteBit(geodata.EnableSeaLevelCorrection);
				//BD  Sea level elevation
				this._writer.WriteBitDouble(geodata.SeaLevelElevation);
				//BD  Coordinate projection radius
				this._writer.WriteBitDouble(geodata.CoordinateProjectionRadius);
				//VT  Coordinate system definition . In AutoCAD 2010 this is a map guide XML string.
				this._writer.WriteVariableText(geodata.CoordinateSystemDefinition);
				//VT  Geo RSS tag.
				this._writer.WriteVariableText(geodata.GeoRssTag);
				break;
			default:
				break;
		}

		//VT  Observation from tag
		this._writer.WriteVariableText(geodata.ObservationFromTag);
		//VT  Observation to tag
		this._writer.WriteVariableText(geodata.ObservationToTag);
		//VT  Observation coverage tag
		this._writer.WriteVariableText(geodata.ObservationCoverageTag);

		//BL Number of geo mesh points
		this._writer.WriteBitLong(geodata.Points.Count);
		foreach (var pt in geodata.Points)
		{
			//2RD Source point
			this._writer.Write2RawDouble(pt.Source);
			//2RD Destination point
			this._writer.Write2RawDouble(pt.Destination);
		}

		//BL Number of geo mesh faces
		this._writer.WriteBitLong(geodata.Faces.Count);
		foreach (var face in geodata.Faces)
		{
			//BL Face index 1
			this._writer.WriteBitLong(face.Index1);
			//BL Face index 2
			this._writer.WriteBitLong(face.Index2);
			//BL Face index 3
			this._writer.WriteBitLong(face.Index3);
		}
	}

	private void writeGroup(Group group)
	{
		//Str TV name of group
		this._writer.WriteVariableText(group.Description);

		//Unnamed BS 1 if group has no name
		this._writer.WriteBitShort((short)(group.IsUnnamed ? 1 : 0));
		//Selectable BS 1 if group selectable
		this._writer.WriteBitShort((short)(group.Selectable ? 1 : 0));

		//Numhandles BL # objhandles in this group
		this._writer.WriteBitLong(group.Entities.Count());
		foreach (var e in group.Entities)
		{
			//the entries in the group(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, e);
		}
	}

	private void writeImageDefinition(ImageDefinition definition)
	{
		//Common:
		//Clsver BL 0 class version
		this._writer.WriteBitLong(definition.ClassVersion);
		//Imgsize 2RD 10 size of image in pixels
		this._writer.Write2RawDouble(definition.Size);
		//Filepath TV 1 path to file
		this._writer.WriteVariableText(definition.FileName);
		//Isloaded B 280 0==no, 1==yes
		this._writer.WriteBit(definition.IsLoaded);
		//Resunits RC 281 0==none, 2==centimeters, 5==inches
		this._writer.WriteByte((byte)definition.Units);
		//Pixelsize 2RD 11 size of one pixel in AutoCAD units
		this._writer.Write2RawDouble(definition.DefaultSize);
	}

	private void writeImageDefinitionReactor(ImageDefinitionReactor definitionReactor)
	{
		//Common:
		//Classver BL 90 class version
		this._writer.WriteBitLong(definitionReactor.ClassVersion);
	}

	private void writeLayout(Layout layout)
	{
		this.writePlotSettings(layout);

		//Common:
		//Layout name TV 1 layout name
		this._writer.WriteVariableText(layout.Name);
		//Tab order BL 71 layout tab order
		this._writer.WriteBitLong(layout.TabOrder);
		//Flag BS 70 layout flags
		this._writer.WriteBitShort((short)layout.LayoutFlags);
		//Ucs origin 3BD 13 layout ucs origin
		this._writer.Write3BitDouble(layout.Origin);
		//Limmin 2RD 10 layout minimum limits
		this._writer.Write2RawDouble(layout.MinLimits);
		//Limmax 2RD 11 layout maximum limits
		this._writer.Write2RawDouble(layout.MaxLimits);
		//Inspoint 3BD 12 layout insertion base point
		this._writer.Write3BitDouble(layout.InsertionBasePoint);
		this._writer.Write3BitDouble(layout.XAxis);
		this._writer.Write3BitDouble(layout.YAxis);
		this._writer.WriteBitDouble(layout.Elevation);
		this._writer.WriteBitShort((short)layout.UcsOrthographicType);
		this._writer.Write3BitDouble(layout.MinExtents);
		this._writer.Write3BitDouble(layout.MaxExtents);

		//R2004 +:
		if (this.R2004Plus)
		{
			//Viewport count RL # of viewports in this layout
			this._writer.WriteBitLong(layout.Viewports.Count());
		}

		//Common:
		//330 associated paperspace block record handle(soft pointer)
		this._writer.HandleReference(DwgReferenceType.SoftPointer, layout.AssociatedBlock);
		//331 last active viewport handle(soft pointer)
		this._writer.HandleReference(DwgReferenceType.SoftPointer, layout.LastActiveViewport);

		//If not present and 76 code is non-zero, then base UCS is taken to be WORLD
		if (layout.UcsOrthographicType == OrthographicType.None)
		{
			//346 base ucs handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
			//345 named ucs handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, layout.UCS);
		}
		else
		{
			//346 base ucs handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, layout.BaseUCS);
			//345 named ucs handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
		}

		//R2004+:
		if (this.R2004Plus)
		{
			foreach (Entities.Viewport viewport in layout.Viewports)
			{
				//Viewport handle(repeats Viewport count times) (soft pointer)
				this._writer.HandleReference(DwgReferenceType.SoftPointer, viewport);
			}
		}
	}

	private void writeLookupActionColumn(BlockLookupAction.ColumnData col)
	{
		this._writer.WriteBitLong(col.NodeId);
		this._writer.WriteBitLong(col.ValueType);
		this._writer.WriteBitLong(col.Type);
		this._writer.WriteBit(col.IsLookupProperty);
		this._writer.WriteVariableText(col.UnmatchedName);
		this._writer.WriteBit(!col.IsReadOnly);
		this._writer.WriteVariableText(col.ConnectionName);
	}

	private void writeMaterial(Material material)
	{
		// 1, 2 -- name + description as bit-text.
		this._writer.WriteVariableText(material.Name);
		this._writer.WriteVariableText(material.Description ?? string.Empty);

		// Ambient color block: method (RC byte), factor (BD), optional RGB (BL).
		this.writeMaterialColor(material.AmbientColorMethod, material.AmbientColorFactor, material.AmbientColor);

		// Diffuse color + diffuse map.
		this.writeMaterialColor(material.DiffuseColorMethod, material.DiffuseColorFactor, material.DiffuseColor);
		this.writeMaterialMap(
			material.DiffuseMapBlendFactor,
			(byte)material.DiffuseProjectionMethod,
			(byte)material.DiffuseTilingMethod,
			(byte)material.DiffuseAutoTransform,
			material.DiffuseMatrix,
			(byte)material.DiffuseMapSource,
			material.DiffuseMapFileName);

		// Specular color + specular map + gloss.
		this.writeMaterialColor(material.SpecularColorMethod, material.SpecularColorFactor, material.SpecularColor);
		this.writeMaterialMap(
			material.SpecularMapBlendFactor,
			(byte)material.SpecularProjectionMethod,
			(byte)material.SpecularTilingMethod,
			(byte)material.SpecularAutoTransform,
			material.SpecularMatrix,
			(byte)material.SpecularMapSource,
			material.SpecularMapFileName);
		this._writer.WriteBitDouble(material.SpecularGlossFactor);

		// Reflection map + opacity scalar.
		this.writeMaterialMap(
			material.ReflectionMapBlendFactor,
			(byte)material.ReflectionProjectionMethod,
			(byte)material.ReflectionTilingMethod,
			(byte)material.ReflectionAutoTransform,
			material.ReflectionMatrix,
			(byte)material.ReflectionMapSource,
			material.ReflectionMapFileName);
		this._writer.WriteBitDouble(material.Opacity);

		// Opacity map.
		this.writeMaterialMap(
			material.OpacityMapBlendFactor,
			(byte)material.OpacityProjectionMethod,
			(byte)material.OpacityTilingMethod,
			(byte)material.OpacityAutoTransform,
			material.OpacityMatrix,
			(byte)material.OpacityMapSource,
			material.OpacityMapFileName);

		// Bump map + refraction index scalar.
		this.writeMaterialMap(
			material.BumpMapBlendFactor,
			(byte)material.BumpProjectionMethod,
			(byte)material.BumpTilingMethod,
			(byte)material.BumpAutoTransform,
			material.BumpMatrix,
			(byte)material.BumpMapSource,
			material.BumpMapFileName);
		this._writer.WriteBitDouble(material.RefractionIndex);

		// Refraction map.
		this.writeMaterialMap(
			material.RefractionMapBlendFactor,
			(byte)material.RefractionProjectionMethod,
			(byte)material.RefractionTilingMethod,
			(byte)material.RefractionAutoTransform,
			material.RefractionMatrix,
			(byte)material.RefractionMapSource,
			material.RefractionMapFileName);

		// Tail block (R2007a+): render-mode hints AutoCAD always emits so the
		// declared body size matches. Defaults sampled from an AutoCAD-produced
		// AC1027 reference: channel_flags = UseDiffuse, rest = 0. Pre-R2007
		// MATERIAL objects end after the refraction block.
		if (this.R2007Plus)
		{
			this._writer.WriteBitDouble(material.Translucence);
			this._writer.WriteBitDouble(material.SelfIllumination);
			this._writer.WriteBitDouble(material.Reflectivity);
			this._writer.WriteBitLong((int)material.IlluminationModel);
			this._writer.WriteBitLong((int)material.ChannelFlags);
			this._writer.WriteBitLong((int)material.Mode);
		}
	}

	private void writeMaterialColor(ColorMethod method, double factor, Color rgb)
	{
		// readMaterial reads a single byte for method, then BD factor, then a
		// BL rgb only when method == Override. Encoder mirrors that.
		this._writer.WriteByte((byte)method);
		this._writer.WriteBitDouble(factor);
		if (method == ColorMethod.Override)
		{
			// True-color tag 0xc2 in the high byte marks the BL as a 24-bit
			// RGB true color instead of an index. ACadSharp's reader strips
			// this byte before constructing the Color so the round-trip works
			// either way; AutoCAD and DWG TrueView actually inspect the tag
			// when rendering. Writing 0 here was making materials come out
			// black under Realistic / Conceptual.
			byte[] arr = new byte[]
			{
				rgb.B,
				rgb.G,
				rgb.R,
				0b11000010
			};
			uint packed = CSUtilities.Converters.LittleEndianConverter.Instance.ToUInt32(arr);
			this._writer.WriteBitLong((int)packed);
		}
	}

	private void writeMaterialMap(double blendFactor, byte projection, byte tiling, byte autoTransform,
		Matrix4 transform, byte source, string fileName)
	{
		// readMaterial sequence: BD blendFactor, RC projection, RC tiling, RC
		// autoTransform, 16 BD matrix entries, RC source, optional T filename.
		this._writer.WriteBitDouble(blendFactor);
		this._writer.WriteByte(projection);
		this._writer.WriteByte(tiling);
		this._writer.WriteByte(autoTransform);
		this.writeMaterialMatrix(transform);
		this._writer.WriteByte(source);

		// Source enum: 0 = scene, 1 = file, 2 = procedural. Only the "file"
		// branch carries a follow-up text token in the binary stream.
		if (source == (byte)MapSource.UseImageFile)
		{
			this._writer.WriteVariableText(fileName ?? string.Empty);
		}
	}

	private void writeMaterialMatrix(Matrix4 m)
	{
		this._writer.WriteBitDouble(m.M00);
		this._writer.WriteBitDouble(m.M01);
		this._writer.WriteBitDouble(m.M02);
		this._writer.WriteBitDouble(m.M03);
		this._writer.WriteBitDouble(m.M10);
		this._writer.WriteBitDouble(m.M11);
		this._writer.WriteBitDouble(m.M12);
		this._writer.WriteBitDouble(m.M13);
		this._writer.WriteBitDouble(m.M20);
		this._writer.WriteBitDouble(m.M21);
		this._writer.WriteBitDouble(m.M22);
		this._writer.WriteBitDouble(m.M23);
		this._writer.WriteBitDouble(m.M30);
		this._writer.WriteBitDouble(m.M31);
		this._writer.WriteBitDouble(m.M32);
		this._writer.WriteBitDouble(m.M33);
	}

	private void writeMLineStyle(MLineStyle mlineStyle)
	{
		//Common:
		//Name TV Name of this style
		this._writer.WriteVariableText(mlineStyle.Name);
		//Desc TV Description of this style
		this._writer.WriteVariableText(mlineStyle.Description);

		short flags = 0;
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.DisplayJoints))
		{
			flags = (short)(flags | 1U);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.FillOn))
		{
			flags = (short)(flags | 2U);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.StartSquareCap))
		{
			flags = (short)(flags | 16U);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.StartRoundCap))
		{
			flags = (short)(flags | 0x20);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.StartInnerArcsCap))
		{
			flags = (short)(flags | 0x40);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.EndSquareCap))
		{
			flags = (short)(flags | 0x100);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.EndRoundCap))
		{
			flags = (short)(flags | 0x200);
		}
		if (mlineStyle.Flags.HasFlag(MLineStyleFlags.EndInnerArcsCap))
		{
			flags = (short)(flags | 0x400);
		}

		//Flags BS A short which reconstitutes the mlinestyle flags as defined in DXF.
		this._writer.WriteBitShort(flags);

		//fillcolor CMC Fill color for this style
		this._writer.WriteCmColor(mlineStyle.FillColor);
		//startang BD Start angle
		this._writer.WriteBitDouble(mlineStyle.StartAngle);
		//endang BD End angle
		this._writer.WriteBitDouble(mlineStyle.EndAngle);

		//linesinstyle RC Number of lines in this style
		this._writer.WriteByte((byte)mlineStyle.Elements.Count());
		foreach (MLineStyle.Element element in mlineStyle.Elements)
		{
			//Offset BD Offset of this segment
			this._writer.WriteBitDouble(element.Offset);
			//Color CMC Color of this segment
			this._writer.WriteCmColor(element.Color);
			//R2018+:
			if (this.R2018Plus)
			{
				//Line type handle H Line type handle (hard pointer)
				this._writer.HandleReference(DwgReferenceType.HardPointer, element.LineType);
			}
			//Before R2018:
			else
			{
				//Ltindex BS Linetype index (yes, index)
				this._writer.WriteBitShort(this.mlineStyleLineTypeIndex(element.LineType));
			}
		}
	}

	private short mlineStyleLineTypeIndex(ACadSharp.Tables.LineType lineType)
	{
		if (lineType == null || lineType.Name.Equals(ACadSharp.Tables.LineType.ByLayerName, StringComparison.OrdinalIgnoreCase)) return short.MaxValue;
		if (lineType.Name.Equals(ACadSharp.Tables.LineType.ByBlockName, StringComparison.OrdinalIgnoreCase)) return short.MaxValue - 1;
		var entries = this._document.LineTypes.Where(l => !l.Name.Equals(ACadSharp.Tables.LineType.ByLayerName, StringComparison.OrdinalIgnoreCase)
			&& !l.Name.Equals(ACadSharp.Tables.LineType.ByBlockName, StringComparison.OrdinalIgnoreCase)).ToList();
		int index = entries.FindIndex(l => l.Name.Equals(lineType.Name, StringComparison.OrdinalIgnoreCase));
		return index < 0 ? short.MaxValue : checked((short)index);
	}

	private void writeMTextAttributeObjectContextData(MTextAttributeObjectContextData mtextContextData)
	{
		throw new NotImplementedException();
	}

	private void writeMultiLeaderAnnotContext(MultiLeaderObjectContextData multiLeaderAnnotContext)
	{
		this.writeAnnotScaleObjectContextData(multiLeaderAnnotContext);

		this.writeMultiLeaderAnnotContextSubObject(multiLeaderAnnotContext);
	}

	private void writeMultiLeaderStyle(MultiLeaderStyle mLeaderStyle)
	{
		if (this.R2010Plus)
		{
			//	BS	179	Version expected: 2
			this._writer.WriteBitShort(2);
		}

		//	BS	170	Content type (see paragraph on LEADER for more details).
		this._writer.WriteBitShort((short)mLeaderStyle.ContentType);
		//	BS	171	Draw multi-leader order (0 = draw content first, 1 = draw leader first)
		this._writer.WriteBitShort((short)mLeaderStyle.MultiLeaderDrawOrder);
		//	BS	172	Draw leader order (0 = draw leader head first, 1 = draw leader tail first)
		this._writer.WriteBitShort((short)mLeaderStyle.LeaderDrawOrder);
		//	BL	90	Maximum number of points for leader
		this._writer.WriteBitLong((short)mLeaderStyle.MaxLeaderSegmentsPoints);
		//	BD	40	First segment angle (radians)
		this._writer.WriteBitDouble(mLeaderStyle.FirstSegmentAngleConstraint);
		//	BD	41	Second segment angle (radians)
		this._writer.WriteBitDouble(mLeaderStyle.SecondSegmentAngleConstraint);
		//	BS	173	Leader type (see paragraph on LEADER for more details).
		this._writer.WriteBitShort((short)mLeaderStyle.PathType);
		//	CMC	91	Leader line color
		this._writer.WriteCmColor(mLeaderStyle.LineColor);

		//	H	340	Leader line type handle (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, mLeaderStyle.LeaderLineType);

		//	BL	92	Leader line weight
		this._writer.WriteBitLong((short)mLeaderStyle.LeaderLineWeight);
		//	B	290	Is landing enabled?
		this._writer.WriteBit(mLeaderStyle.EnableLanding);
		//	BD	42	Landing gap
		this._writer.WriteBitDouble(mLeaderStyle.LandingGap);
		//	B	291	Auto include landing (is dog-leg enabled?)
		this._writer.WriteBit(mLeaderStyle.EnableDogleg);
		//	BD	43	Landing distance
		this._writer.WriteBitDouble(mLeaderStyle.LandingDistance);
		//	TV	3	Style description
		this._writer.WriteVariableText(mLeaderStyle.Description);

		//	H	341	Arrow head block handle (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, mLeaderStyle.Arrowhead);

		//	BD	44	Arrow head size
		this._writer.WriteBitDouble(mLeaderStyle.ArrowheadSize);
		//	TV	300	Text default
		this._writer.WriteVariableText(mLeaderStyle.DefaultTextContents);

		//	H	342	Text style handle (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, mLeaderStyle.TextStyle);

		//	BS	174	Left attachment (see paragraph on LEADER for more details).
		this._writer.WriteBitShort((short)mLeaderStyle.TextLeftAttachment);
		//	BS	178	Right attachment (see paragraph on LEADER for more details).
		this._writer.WriteBitShort((short)mLeaderStyle.TextRightAttachment);
		//	BS	175	Text angle type (see paragraph on LEADER for more details).
		this._writer.WriteBitShort((short)mLeaderStyle.TextAngle);
		//	BS	176	Text alignment type
		this._writer.WriteBitShort((short)mLeaderStyle.TextAlignment);
		//	CMC	93	Text color
		this._writer.WriteCmColor(mLeaderStyle.TextColor);
		//	BD	45	Text height
		this._writer.WriteBitDouble(mLeaderStyle.TextHeight);
		//	B	292	Text frame enabled
		this._writer.WriteBit(mLeaderStyle.TextFrame);
		//	B	297	Always align text left
		this._writer.WriteBit(mLeaderStyle.TextAlignAlwaysLeft);
		//	BD	46	Align space
		this._writer.WriteBitDouble(mLeaderStyle.AlignSpace);

		//	H	343	Block handle (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, mLeaderStyle.BlockContent);

		//	CMC	94	Block color
		this._writer.WriteCmColor(mLeaderStyle.BlockContentColor);
		//	3BD	47,49,140	Block scale vector
		this._writer.Write3BitDouble(mLeaderStyle.BlockContentScale);
		//	B	293	Is block scale enabled
		this._writer.WriteBit(mLeaderStyle.EnableBlockContentScale);
		//	BD	141	Block rotation (radians)
		this._writer.WriteBitDouble(mLeaderStyle.BlockContentRotation);
		//	B	294	Is block rotation enabled
		this._writer.WriteBit(mLeaderStyle.EnableBlockContentRotation);
		//	BS	177	Block connection type (0 = MLeader connects to the block extents, 1 = MLeader connects to the block base point)
		this._writer.WriteBitShort((short)mLeaderStyle.BlockContentConnection);
		//	BD	142	Scale factor
		this._writer.WriteBitDouble(mLeaderStyle.ScaleFactor);
		//	B	295	Property changed, meaning not totally clear
		//	might be set to true if something changed after loading,
		//	or might be used to trigger updates in dependent MLeaders.
		//	sequence seems to be different in DXF
		this._writer.WriteBit(mLeaderStyle.OverwritePropertyValue);
		//	B	296	Is annotative?
		this._writer.WriteBit(mLeaderStyle.IsAnnotative);
		//	BD	143	Break size
		this._writer.WriteBitDouble(mLeaderStyle.BreakGapSize);

		if (this.R2010Plus)
		{
			//	BS	271	Attachment direction (see paragraph on LEADER for more details).
			this._writer.WriteBitShort((short)mLeaderStyle.TextAttachmentDirection);
			//	BS	273	Top attachment (see paragraph on LEADER for more details).
			this._writer.WriteBitShort((short)mLeaderStyle.TextBottomAttachment);
			//	BS	272	Bottom attachment (see paragraph on LEADER for more details).
			this._writer.WriteBitShort((short)mLeaderStyle.TextTopAttachment);
		}

		if (this.R2013Plus)
		{
			//	B	298 Undocumented, found in DXF
			this._writer.WriteBit(mLeaderStyle.UnknownFlag298);
		}
	}

	private void writeObject(NonGraphicalObject obj)
	{
		if (obj == null || this.Map.ContainsKey(obj.Handle)) return;
		if (this.skipEntry(obj, out bool notify))
		{
			if (notify)
			{
				this.notify($"Object type not implemented {obj.GetType().FullName}", NotificationType.NotImplemented);
			}
			return;
		}

		this.writeCommonNonEntityData(obj);

		switch (obj)
		{
			case AcdbPlaceHolder acdbPlaceHolder:
				this.writeAcdbPlaceHolder(acdbPlaceHolder);
				break;
			case BlockLinearParameter blockLinearParameter:
				this.writeBlockLinearParameter(blockLinearParameter);
				break;
			case BlockRotationParameter blockRotationParameter:
				this.writeBlockRotationParameter(blockRotationParameter);
				break;
			case BlockPointParameter blockPointParameter:
				this.writeBlockPointParameter(blockPointParameter);
				break;
			case BlockVisibilityParameter blockVisibilityParameter:
				this.writeBlockVisibilityParameter(blockVisibilityParameter);
				break;
			case BlockLookupParameter blockLookupParameter:
				this.writeBlockLookupParameter(blockLookupParameter);
				break;
			case BlockAlignmentParameter blockAlignmentParameter:
				this.writeBlockAlignmentParameter(blockAlignmentParameter);
				break;
			case BlockBasePointParameter blockBasePointParameter:
				this.writeBlockBasePointParameter(blockBasePointParameter);
				break;
			case BlockFlipParameter blockFlipParameter:
				this.writeBlockFlipParameter(blockFlipParameter);
				break;
			case BlockXYParameter blockXYParameter:
				this.writeBlockXYParameter(blockXYParameter);
				break;
			case BlockPolarParameter blockPolarParameter:
				this.writeBlockPolarParameter(blockPolarParameter);
				break;
			case BlockVisibilityGrip blockVisibilityGrip:
				this.writeBlockGrip(blockVisibilityGrip);
				break;
			case BlockRepresentationData blockRepresentation:
				this.writeBlockRepresentationData(blockRepresentation);
				break;
			case BlockAlignmentGrip blockAlignmentGrip:
				this.writeBlockAlignmentGrip(blockAlignmentGrip);
				break;
			case BlockFlipGrip blockFlipGrip:
				this.writeBlockFlipGrip(blockFlipGrip);
				break;
			case BlockPolarGrip blockPolarGrip:
				this.writeBlockGrip(blockPolarGrip);
				break;
			case BlockLinearGrip blockLinearGrip:
				this.writeBlockLinearGrip(blockLinearGrip);
				break;
			case BlockRotationGrip blockRotationGrip:
				this.writeBlockGrip(blockRotationGrip);
				break;
			case BlockXYGrip blockXYGrip:
				this.writeBlockGrip(blockXYGrip);
				break;
			case BlockLookupGrip blockLookupGrip:
				this.writeBlockGrip(blockLookupGrip);
				break;
			case BlockGripLocationComponent blockGripLocationComponent:
				this.writeBlockGripLocationComponent(blockGripLocationComponent);
				break;
			case BlockPolarStretchAction blockPolarStretchAction:
				this.writeBlockPolarStretchAction(blockPolarStretchAction);
				break;
			case BlockFlipAction blockFlipAction:
				this.writeBlockFlipAction(blockFlipAction);
				break;
			case BlockArrayAction blockArrayAction:
				this.writeBlockArrayAction(blockArrayAction);
				break;
			case BlockScaleAction blockScaleAction:
				this.writeBlockScaleAction(blockScaleAction);
				break;
			case BlockRotationAction blockRotationAction:
				this.writeBlockRotationAction(blockRotationAction);
				break;
			case BlockMoveAction blockMoveAction:
				this.writeBlockMoveAction(blockMoveAction);
				break;
			case BlockStretchAction blockStretchAction:
				this.writeBlockStretchAction(blockStretchAction);
				break;
			case BlockLookupAction blockLookupAction:
				this.writeBlockLookupAction(blockLookupAction);
				break;
			case BookColor bookColor:
				this.writeBookColor(bookColor);
				break;
			case BlockReferenceObjectContextData blockContextData:
				this.writeBlockReferenceObjectContextData(blockContextData);
				break;
			case CadDictionaryWithDefault dictionarydef:
				this.writeCadDictionaryWithDefault(dictionarydef);
				break;
			case CadDictionary dictionary:
				this.writeDictionary(dictionary);
				break;
			case DictionaryVariable dictionaryVariable:
				this.writeDictionaryVariable(dictionaryVariable);
				break;
			case DimensionAssociation dimAssoc:
				this.writeDimensionAssociation(dimAssoc);
				break;
			case DynamicBlockPurgePreventer dynamicBlockPurge:
				this.writeDynamicBlockPurgePreventer(dynamicBlockPurge);
				break;
			case EvaluationGraph evaluationGraph:
				this.writeEvaluationGraph(evaluationGraph);
				break;
			case GeoData geodata:
				this.writeGeoData(geodata);
				break;
			case Group group:
				this.writeGroup(group);
				break;
			case ImageDefinitionReactor definitionReactor:
				this.writeImageDefinitionReactor(definitionReactor);
				break;
			case ImageDefinition definition:
				this.writeImageDefinition(definition);
				break;
			case Layout layout:
				this.writeLayout(layout);
				break;
			case Material material:
				this.writeMaterial(material);
				break;
			case MLineStyle style:
				this.writeMLineStyle(style);
				break;
			case MultiLeaderStyle multiLeaderStyle:
				this.writeMultiLeaderStyle(multiLeaderStyle);
				break;
			case MultiLeaderObjectContextData multiLeaderObjectContextData:
				this.writeMultiLeaderAnnotContext(multiLeaderObjectContextData);
				break;
			case PdfUnderlayDefinition pdfDefinition:
				this.writePdfDefinition(pdfDefinition);
				break;
			case PlotSettings plotsettings:
				this.writePlotSettings(plotsettings);
				break;
			case RasterVariables rasterVariables:
				this.writeRasterVariables(rasterVariables);
				break;
			case Scale scale:
				this.writeScale(scale);
				break;
			case SortEntitiesTable sorttables:
				this.writeSortEntitiesTable(sorttables);
				break;
			case SpatialFilter spatialFilter:
				this.writeSpatialFilter(spatialFilter);
				break;
			case TableStyle tableStyle:
				this.writeTableStyle(tableStyle);
				break;
			case MTextAttributeObjectContextData mtextContextData:
				this.writeMTextAttributeObjectContextData(mtextContextData);
				break;
			case WipeoutVariables wipeoutVariables:
				this.writeWipeoutVariables(wipeoutVariables);
				break;
			case Field field:
				this.writeField(field);
				break;
			case FieldList fieldList:
				this.writeFieldList(fieldList);
				break;
			case VisualStyle visualStyle:
				this.writeVisualStyle(visualStyle);
				break;
			case XRecord record:
				this.writeXRecord(record);
				break;
			default:
				throw new NotImplementedException($"Object not implemented : {obj.GetType().FullName}");
		}

		this.registerObject(obj);
	}

	private void writeObjectContextData(ObjectContextData objectContextData)
	{
		//BS	70	Version.
		this._writer.WriteBitShort(objectContextData.Version);
		//B	-	Has file to extension dictionary.
		this._writer.WriteBit(objectContextData.HasFileToExtensionDictionary);
		//B	290	Default flag.
		this._writer.WriteBit(objectContextData.Default);
	}

	private void writeObjects()
	{
		while (this._objects.Any())
		{
			NonGraphicalObject obj = this._objects.Dequeue();

			this.writeObject(obj);
		}
	}

	private void writeOsnapPointRef(DimensionAssociation.OsnapPointRef osnap, int depth = 0)
	{
		if (depth > 16) throw new InvalidDataException("Excessive nested dimension point references.");
		osnap ??= new DimensionAssociation.OsnapPointRef();
		this._writer.WriteVariableText(DimensionAssociation.OsnapPointRefClassName);
		this._writer.WriteByte((byte)osnap.ObjectOsnapType);
		var geometry = osnap.GeometryPath.Count > 0 ? osnap.GeometryPath
			: osnap.Geometry == null ? new List<CadObject>() : new List<CadObject> { osnap.Geometry };
		this._writer.WriteBitLong(geometry.Count);
		foreach (var obj in geometry) this._writer.HandleReference(DwgReferenceType.SoftPointer, obj);
		if (osnap.ObjectOsnapType != ObjectOsnapType.None)
		{
			this._writer.WriteBitLong((int)osnap.SubentType);
			this._writer.WriteBitLong(osnap.GsMarker);
			this._writer.WriteBitLong(osnap.XrefPaths.Count);
			foreach (var path in osnap.XrefPaths) this._writer.WriteVariableText(path);
		}
		this._writer.WriteBitDouble(osnap.GeometryParameter);
		this._writer.Write3BitDouble(osnap.OsnapPoint);
		if (osnap.ObjectOsnapType == ObjectOsnapType.Intersection || osnap.ObjectOsnapType == ObjectOsnapType.ApparentIntersection)
		{
			this._writer.WriteBitLong(osnap.IntersectionGeometry.Count);
			foreach (var obj in osnap.IntersectionGeometry) this._writer.HandleReference(DwgReferenceType.HardPointer, obj);
			this._writer.WriteBitLong((int)osnap.IntersectionSubType);
			this._writer.WriteBitLong(osnap.IntersectionGsMarker);
			this._writer.WriteBitLong(osnap.IntersectionXrefPaths.Count);
			foreach (var path in osnap.IntersectionXrefPaths) this._writer.WriteVariableText(path);
		}
		this._writer.WriteBit(osnap.HasLastPointRef);
		if (osnap.HasLastPointRef) this.writeOsnapPointRef(osnap.LastPointRef, depth + 1);
	}

	private void writeParameterValueSet(ParameterValueSet valueSet)
	{
		_writer.WriteBitLong((int)valueSet.Type);
		_writer.WriteBitDouble(valueSet.Minimum);
		_writer.WriteBitDouble(valueSet.Maximum);
		_writer.WriteBitDouble(valueSet.Increment);

		_writer.WriteBitLong(valueSet.AllowedValues.Count);
		foreach (double value in valueSet.AllowedValues)
		{
			_writer.WriteBitDouble(value);
		}
	}

	private void writePdfDefinition(PdfUnderlayDefinition definition)
	{
		this._writer.WriteVariableText(definition.File);
		this._writer.WriteVariableText(definition.Page);
	}

	private void writePlotSettings(PlotSettings plot)
	{
		//Common:
		//Page setup name TV 1 plotsettings page setup name
		this._writer.WriteVariableText(plot.PageName);
		//Printer / Config TV 2 plotsettings printer or configuration file
		this._writer.WriteVariableText(plot.SystemPrinterName);
		//Plot layout flags BS 70 plotsettings plot layout flag
		this._writer.WriteBitShort((short)plot.Flags);

		//Left Margin BD 40 plotsettings left margin in millimeters
		this._writer.WriteBitDouble(plot.UnprintableMargin.Left);
		//Bottom Margin BD 41 plotsettings bottom margin in millimeters
		this._writer.WriteBitDouble(plot.UnprintableMargin.Bottom);
		//Right Margin BD 42 plotsettings right margin in millimeters
		this._writer.WriteBitDouble(plot.UnprintableMargin.Right);
		//Top Margin BD 43 plotsettings top margin in millimeters
		this._writer.WriteBitDouble(plot.UnprintableMargin.Top);

		//Paper Width BD 44 plotsettings paper width in millimeters
		this._writer.WriteBitDouble(plot.PaperWidth);
		//Paper Height BD 45 plotsettings paper height in millimeters
		this._writer.WriteBitDouble(plot.PaperHeight);

		//Paper Size TV 4 plotsettings paper size
		this._writer.WriteVariableText(plot.PaperSize);

		//Plot origin 2BD 46,47 plotsettings origin offset in millimeters
		this._writer.WriteBitDouble(plot.PlotOriginX);
		this._writer.WriteBitDouble(plot.PlotOriginY);

		//Paper units BS 72 plotsettings plot paper units
		this._writer.WriteBitShort((short)plot.PaperUnits);
		//Plot rotation BS 73 plotsettings plot rotation
		this._writer.WriteBitShort((short)plot.PaperRotation);
		//Plot type BS 74 plotsettings plot type
		this._writer.WriteBitShort((short)plot.PlotType);

		//Window min 2BD 48,49 plotsettings plot window area lower left
		this._writer.WriteBitDouble(plot.WindowLowerLeftX);
		this._writer.WriteBitDouble(plot.WindowLowerLeftY);
		//Window max 2BD 140,141 plotsettings plot window area upper right
		this._writer.WriteBitDouble(plot.WindowUpperLeftX);
		this._writer.WriteBitDouble(plot.WindowUpperLeftY);

		//R13 - R2000 Only:
		if (this._version >= ACadVersion.AC1012 && this._version <= ACadVersion.AC1015)
		{
			//Plot view name T 6 plotsettings plot view name
			this._writer.WriteVariableText(plot.PlotViewName);
		}

		//Common:
		//Real world units BD 142 plotsettings numerator of custom print scale
		this._writer.WriteBitDouble(plot.NumeratorScale);
		//Drawing units BD 143 plotsettings denominator of custom print scale
		this._writer.WriteBitDouble(plot.DenominatorScale);
		//Current style sheet TV 7 plotsettings current style sheet
		this._writer.WriteVariableText(plot.StyleSheet);
		//Scale type BS 75 plotsettings standard scale type
		this._writer.WriteBitShort((short)plot.ScaledFit);
		//Scale factor BD 147 plotsettings scale factor
		this._writer.WriteBitDouble(plot.StandardScale);
		//Paper image origin 2BD 148,149 plotsettings paper image origin
		this._writer.Write2BitDouble(plot.PaperImageOrigin);

		//R2004+:
		if (this.R2004Plus)
		{
			//Shade plot mode BS 76
			this._writer.WriteBitShort((short)plot.ShadePlotMode);
			//Shade plot res.Level BS 77
			this._writer.WriteBitShort((short)plot.ShadePlotResolutionMode);
			//Shade plot custom DPI BS 78
			this._writer.WriteBitShort(plot.ShadePlotDPI);

			//6 plot view handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
		}

		//R2007 +:
		if (this.R2007Plus)
		{
			//Visual Style handle(soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, null);
		}
	}

	private void writeRasterVariables(RasterVariables vars)
	{
		//Common:
		//Classver BL 90 classversion
		this._writer.WriteBitLong(vars.ClassVersion);
		//Dispfrm BS 70 displayframe
		this._writer.WriteBitShort(vars.IsDisplayFrameShown ? (short)1 : (short)0);
		//Dispqual BS 71 display quality
		this._writer.WriteBitShort((short)vars.DisplayQuality);
		//Units BS 72 units
		this._writer.WriteBitShort((short)vars.Units);
	}

	private void writeRowCellStyle(TableStyle.CellStyle style)
	{
		//Text style ID H 7 Hard pointer.
		this._writer.HandleReference(DwgReferenceType.HardPointer, style.TextStyle);

		//Text height BD 140
		this._writer.WriteBitDouble(style.TextHeight);
		//Text alignment BS 170 Top left = 1, top center = 2, top right = 3, middle
		//left = 4, middle center = 5, middle right = 6,
		//bottom left = 7, bottom center = 8, bottom right = 9
		this._writer.WriteBitShort((short)style.CellAlignment);
		//Text color CMC 62
		this._writer.WriteCmColor(style.TextColor, this.R2004Pre);
		//Fill color CMC 63
		this._writer.WriteCmColor(style.BackgroundColor, this.R2004Pre);
		//Background color enabled B 283
		this._writer.WriteBit(style.IsFillColorOn);

		// Begin repeat 6 times (borders: top, horizontal inside, bottom, left, vertical inside, right, in Begin repeat 6 times
		// (borders: top, horizontal inside, bottom, left, vertical inside, right, in this order)
		this.writeBorderStyle(style.TopBorder);
		this.writeBorderStyle(style.HorizontalInsideBorder);
		this.writeBorderStyle(style.BottomBorder);
		this.writeBorderStyle(style.LeftBorder);
		this.writeBorderStyle(style.VerticalInsideBorder);
		this.writeBorderStyle(style.RightBorder);

		//R2007+
		if (this.R2007Plus)
		{
			//Data type BL 90 As defined in the ACAD_TABLE entity.
			this._writer.WriteBitLong(style.ValueDataType);
			//Data unit type BL 91 As defined in the ACAD_TABLE entity.
			this._writer.WriteBitLong(style.ValueUnitType);
			//Format string TV 1
			this._writer.WriteVariableText(style.ValueFormatString);
		}
	}

	private void writeScale(Scale scale)
	{
		//BS	70	Unknown(ODA writes 0).
		this._writer.WriteBitShort(0);
		//TV	300	Name
		this._writer.WriteVariableText(scale.Name);
		//BD	140	Paper units(numerator)
		this._writer.WriteBitDouble(scale.PaperUnits);
		//BD	141	Drawing units(denominator, divided by 10).
		this._writer.WriteBitDouble(scale.DrawingUnits);
		//B	290	Has unit scale
		this._writer.WriteBit(scale.IsUnitScale);
	}

	private void writeSortEntitiesTable(SortEntitiesTable sortEntitiesTable)
	{
		//parenthandle (soft pointer)
		this._writer.HandleReference(DwgReferenceType.SoftPointer, sortEntitiesTable.BlockOwner);

		//Common:
		//Numentries BL number of entries
		this._writer.WriteBitLong(sortEntitiesTable.Count());
		foreach (var item in sortEntitiesTable)
		{
			//Sort handle(numentries of these, CODE 0, i.e.part of the main bit stream, not of the handle bit stream!).
			//The sort handle does not have to point to an entity (but it can).
			//This is just the handle used for determining the drawing order of the entity specified by the entity handle in the handle bit stream.
			//When the sortentstable doesn’t have a
			//mapping from entity handle to sort handle, then the entity’s own handle is used for sorting.
			this._writer.Main.HandleReference(item.SortHandle);
			this._writer.HandleReference(DwgReferenceType.SoftPointer, item.Entity);
		}
	}

	private void writeSpatialFilter(SpatialFilter filter)
	{
		//Common:
		//Numpts BS 70 number of points
		this._writer.WriteBitShort((short)filter.BoundaryPoints.Count);
		//Repeat numpts times:
		foreach (var pt in filter.BoundaryPoints)
		{
			//pt0 2RD 10 a point on the clip boundary
			this._writer.Write2RawDouble(pt);
		}

		//Extrusion 3BD 210 extrusion
		this._writer.Write3BitDouble(filter.Normal);
		//Clipbdorg 3BD 10 clip bound origin
		this._writer.Write3BitDouble(filter.Origin);
		//Dispbound BS 71 display boundary
		this._writer.WriteBitShort((short)(filter.DisplayBoundary ? 1 : 0));
		//Frontclipon BS 72 1 if front clip on
		this._writer.WriteBitShort((short)(filter.ClipFrontPlane ? 1 : 0));
		if (filter.ClipFrontPlane)
		{
			//Frontdist BD 40 front clip dist(present if frontclipon == 1)
			this._writer.WriteBitDouble(filter.FrontDistance);
		}

		//Backclipon BS 73 1 if back clip on
		this._writer.WriteBitShort((short)(filter.ClipBackPlane ? 1 : 0));
		if (filter.ClipBackPlane)
		{
			//Backdist BD 41 back clip dist(present if backclipon == 1)
			this._writer.WriteBitDouble(filter.BackDistance);
		}

		//Invblktr 12BD 40 inverse block transformation matrix
		//(double[4][3], column major order)
		this.write4x3Matrix(filter.InverseInsertTransform);
		//clipbdtr 12BD 40 clip bound transformation matrix
		//(double[4][3], column major order)
		this.write4x3Matrix(filter.InsertTransform);
	}

	private void writeState(BlockVisibilityParameter.State state)
	{
		this._writer.WriteVariableText(state.Name);

		this._writer.WriteBitLong(state.Entities.Count);
		foreach (Entities.Entity entity in state.Entities)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, entity);
		}

		this._writer.WriteBitLong(state.Expressions.Count);
		foreach (EvaluationExpression expression in state.Expressions)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, expression);
		}
	}

	private void writeStringCadValue(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			this._writer.WriteBitLong(0);
			return;
		}

		byte[] bytes;
		if (this.R2007Plus)
		{
			bytes = System.Text.Encoding.Unicode.GetBytes(value);
			this._writer.WriteBitLong(bytes.Length + 2);
			this._writer.WriteBytes(bytes);
			this._writer.WriteByte(0);
			this._writer.WriteByte(0);
		}
		else
		{
			bytes = this._writer.Encoding.GetBytes(value);
			this._writer.WriteBitLong(bytes.Length + 1);
			this._writer.WriteBytes(bytes);
			this._writer.WriteByte(0);
		}
	}

	private void writeStringInStream(StreamIO ms, string text)
	{
		if (this.R2007Plus)
		{
			if (string.IsNullOrEmpty(text))
			{
				ms.Write<short>(0);
				return;
			}

			ms.Write<short>((short)text.Length);
			ms.Write(text, System.Text.Encoding.Unicode);
		}
		else if (string.IsNullOrEmpty(text))
		{
			ms.Write<short>(0);
			ms.Write((byte)CadUtils.GetCodeIndex((CodePage)this._writer.Encoding.CodePage));
		}
		else
		{
			ms.Write<short>((short)text.Length);
			ms.Write((byte)CadUtils.GetCodeIndex((CodePage)this._writer.Encoding.CodePage));
			ms.Write(text, this._writer.Encoding);
		}
	}

	private void writeTableStyle(TableStyle tableStyle)
	{
		if (this.R2007Plus)
		{
			var legacy = tableStyle.XDictionary?.GetEntry<XRecord>("ACAD_XREC_ROUNDTRIP");
			if (legacy != null && legacy.Entries.Any(e => e.Code == 102 && e.Value as string == "ACAD_ROUNDTRIP_PRE2007_TABLESTYLE"))
			{
				var legacyStyles = new[] { tableStyle.DataCellStyle, tableStyle.TitleCellStyle, tableStyle.HeaderCellStyle };
				for (int i = 0; i < legacyStyles.Length; i++)
				{
					object type = legacy.Entries.FirstOrDefault(e => e.Code == 90 + i * 2)?.Value;
					object unit = legacy.Entries.FirstOrDefault(e => e.Code == 91 + i * 2)?.Value;
					object format = legacy.Entries.FirstOrDefault(e => e.Code == 1 + i)?.Value;
					if (type is int dataType) legacyStyles[i].ValueDataType = dataType;
					if (unit is int unitType) legacyStyles[i].ValueUnitType = unitType;
					if (format is string text) legacyStyles[i].ValueFormatString = text;
				}
			}
		}
		if (!this.R2010Plus)
		{
			//TABLESTYLE format until R21
			//Common:
			//Description TV 3
			this._writer.WriteVariableText(tableStyle.Description);
			//Flow direction BS 70 0 = down, 1 = up
			this._writer.WriteBitShort((short)tableStyle.FlowDirection);
			//Bit flags BS 71 Meaning unknown.
			this._writer.WriteBitShort((short)tableStyle.Flags);
			//Horizontal cell margin BD 40
			this._writer.WriteBitDouble(tableStyle.HorizontalCellMargin);
			//Vertical cell margin BD 41
			this._writer.WriteBitDouble(tableStyle.VerticalCellMargin);
			//Suppress title B 280
			this._writer.WriteBit(tableStyle.SuppressTitle);
			//Suppress header B 281
			this._writer.WriteBit(tableStyle.SuppressHeaderRow);

			//Begin repeat 3 times (data, title and header row styles in this order)
			this.writeRowCellStyle(tableStyle.DataCellStyle);
			this.writeRowCellStyle(tableStyle.TitleCellStyle);
			this.writeRowCellStyle(tableStyle.HeaderCellStyle);

			return;
		}

		//RC - Unknown
		this._writer.WriteByte(0);
		//Description TV 3
		this._writer.WriteVariableText(tableStyle.Description);
		//BL - Unknown
		this._writer.WriteBitLong(0);
		//BL - Unknown
		this._writer.WriteBitLong(0);
		//H - Unknown(hard owner)
		this._writer.HandleReference(DwgReferenceType.HardOwnership, null);

		//… The cell style with name “Table”, see paragraph 20.4.101.4.
		this.writeCellStyleWithId(tableStyle.TableCellStyle);

		//BL The number of cell styles (should be 3), the non-custom cell styles are present
		//only in the CELLSTYLEMAP.
		var styles = new List<TableStyle.CellStyle>();
		if (tableStyle.TitleCellStyle != null)
		{
			styles.Add(tableStyle.TitleCellStyle);
		}

		if (tableStyle.HeaderCellStyle != null)
		{
			styles.Add(tableStyle.HeaderCellStyle);
		}

		if (tableStyle.DataCellStyle != null)
		{
			styles.Add(tableStyle.DataCellStyle);
		}

		styles.AddRange(tableStyle.CellStyles.Concat(tableStyle.XDictionary?.OfType<CellStyleMap>().SelectMany(m => m.CellStyles) ?? Enumerable.Empty<TableStyle.CellStyle>()).GroupBy(style => style.Id).Select(group => group.First()));

		this._writer.WriteBitLong(styles.Count);
		for (int i = 0; i < 3; i++)
		{
			//Index starting by 1
			this._writer.WriteBitLong(i + 1);
			this.writeCellStyleWithId(styles[i]);
		}

		int index = 101;
		foreach (var cellStyle in tableStyle.CellStyles.Concat(tableStyle.XDictionary?.OfType<CellStyleMap>().SelectMany(m => m.CellStyles) ?? Enumerable.Empty<TableStyle.CellStyle>()).GroupBy(style => style.Id).Select(group => group.First()))
		{
			if (cellStyle == tableStyle.TitleCellStyle
				|| cellStyle == tableStyle.HeaderCellStyle
				|| cellStyle == tableStyle.DataCellStyle)
			{
				continue;
			}

			//… The cell style fields, see paragraph 20.4.101.4.
			//Index starting by 1
			this._writer.WriteBitLong(index);
			this.writeCellStyleWithId(cellStyle);
			index++;
		}
	}

	private void writeVisualStyle(VisualStyle visualStyle)
	{
		int propertyIndex = 0;
		//WARNING: this object is not documented, the fields have been found using exploration methods and matching them with the dxf file

		//2 Name
		this._writer.WriteVariableText(visualStyle.Description);
		//70
		this._writer.WriteBitLong(visualStyle.Type);

		if (this.R2010Plus)
		{
			//177 Unknown, extended lighting model
			this._writer.WriteBitShort(visualStyle.DwgLightingModel ?? (this.R2013Plus ? (short)3 : (short)2));
			//291
			this._writer.WriteBit(visualStyle.InternalUseOnlyFlag);
		}

		//Write face
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.FaceLightingModel));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.FaceLightingQuality));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.FaceColorMode));

		if (this.R2010Plus)
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.FaceModifiers));
		}

		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.FaceSpecularLevel));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.FaceOpacityLevel));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.FaceStyleMonoColor));

		if (!this.R2010Plus)
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.FaceModifiers));
		}

		//Write edge
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.EdgeStyleModel));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeStyle));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.EdgeIntersectionColor));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.EdgeObscuredColor));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.EdgeObscuredLineType));

		if (this.R2010Plus)
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.EdgeIntersectionLineType));
		}

		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.EdgeCreaseAngle));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeModifiers));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.EdgeColor));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.OpacityLevel));

		if (this.R2010Plus)
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeWidth));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeOverhang));
		}
		else
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitShort((short)visualStyle.EdgeWidth));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitShort((short)visualStyle.EdgeOverhang));
		}

		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeJitter));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.EdgeSilhouetteColor));

		if (this.R2010Plus)
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeSilhouetteWidth));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.HaloGap));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.EdgeIsolineCount));
		}
		else
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitShort((short)visualStyle.EdgeSilhouetteWidth));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteByte((byte)visualStyle.HaloGap));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitShort((short)visualStyle.EdgeIsolineCount));
		}

		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.PrecisionFlag));

		if (!this.R2010Plus)
		{
			this._writer.WriteBitShort((short)visualStyle.EdgeApplyStyleFlag);
			this._writer.WriteBitShort((short)visualStyle.EdgeIntersectionLineType);
		}

		//Write display
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.DisplaySettings));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.Brightness));
		this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.ShadowType));

		if (this._version == ACadVersion.AC1021)
		{
			//Unknown
			this._writer.WriteBitDouble(0.0);
		}

		if (this.R2007Pre)
		{
			//Internal use only flag
			this._writer.WriteBit(visualStyle.InternalUseOnlyFlag);
		}

		if (this.R2013Plus)
		{
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.DrawOrderEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.ViewportTransparencyEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.LightingEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.PosterEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.MonoEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.BlurEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.PencilEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.BloomEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.PastelEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.BlurAmount));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.PencilAngle));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.PencilScale));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.PencilPattern));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.PencilColor));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.BloomThreshold));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.BloomRadius));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.TintColor));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.FaceAdjustmentEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.PostContrast));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.PostBrightness));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.PostPower));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.TintEffectEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong(visualStyle.BloomIntensity));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteCmColor(visualStyle.Color));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.Transparency));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitLong((int)visualStyle.EdgeWiggleAmount));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteVariableText(visualStyle.EdgeTexturePath));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBit(visualStyle.DepthOfFieldEnabled));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.FocusDistance));
			this.writeVisualStyleProperty(visualStyle, ref propertyIndex, () => this._writer.WriteBitDouble(visualStyle.FocusWidth));
		}
	}

	private void writeVisualStyleProperty(VisualStyle style, ref int index, Action write)
	{
		write();

		if (this.R2010Plus)
		{
			//Unknown short S, 176 in the dxf, usually 1
			this._writer.WriteBitShort(index < style.DwgPropertyOperations.Count ? style.DwgPropertyOperations[index] : (short)1);
			index++;
		}
	}

	private void writeWipeoutVariables(WipeoutVariables wipeoutVariables)
	{
		//Common:
		//Dispfrm BS 70 display image frame
		this._writer.WriteBitShort(wipeoutVariables.DisplayImageFrame ? (short)1 : (short)0);
	}

	private void writeXRecord(XRecord xrecord)
	{
		MemoryStream stream = new MemoryStream();
		StreamIO ms = new StreamIO(stream);
		ms.EndianConverter = new LittleEndianConverter();

		foreach (XRecord.Entry entry in xrecord.Entries)
		{
			if (entry.Value == null)
			{
				continue;
			}

			ms.Write<short, LittleEndianConverter>((short)entry.Code);
			GroupCodeValueType groupValueType = GroupCodeValue.TransformValue(entry.Code);

			switch (groupValueType)
			{
				case GroupCodeValueType.Byte:
				case GroupCodeValueType.Bool:
					ms.Write(Convert.ToByte(entry.Value, CultureInfo.InvariantCulture));
					break;
				case GroupCodeValueType.Int16:
				case GroupCodeValueType.ExtendedDataInt16:
					ms.Write(Convert.ToInt16(entry.Value, CultureInfo.InvariantCulture));
					break;
				case GroupCodeValueType.Int32:
				case GroupCodeValueType.ExtendedDataInt32:
					ms.Write(Convert.ToInt32(entry.Value, CultureInfo.InvariantCulture));
					break;
				case GroupCodeValueType.Int64:
					ms.Write(Convert.ToInt64(entry.Value, CultureInfo.InvariantCulture));
					break;
				case GroupCodeValueType.Double:
				case GroupCodeValueType.ExtendedDataDouble:
					double d = (entry.Value as double?).Value;
					ms.Write<double>(d);
					break;
				case GroupCodeValueType.Point3D:
					XYZ xyz = (entry.Value as XYZ?).Value;
					ms.Write<double>(xyz.X);
					ms.Write<double>(xyz.Y);
					ms.Write<double>(xyz.Z);
					break;
				case GroupCodeValueType.Chunk:
				case GroupCodeValueType.ExtendedDataChunk:
					byte[] array = (byte[])entry.Value;
					ms.Write<byte>((byte)array.Length);
					ms.WriteBytes(array);
					break;
				case GroupCodeValueType.Handle:
					var obj = entry.GetReference();
					ms.Write<ulong>(obj?.Handle ?? 0);
					break;
				case GroupCodeValueType.String:
				case GroupCodeValueType.ExtendedDataString:
					string text = Convert.ToString(entry.Value, CultureInfo.InvariantCulture);
					this.writeStringInStream(ms, text);
					break;
				case GroupCodeValueType.ObjectId:
				case GroupCodeValueType.ExtendedDataHandle:
					obj = entry.GetReference();
					if (obj == null)
					{
						ms.Write<ulong>(0);
					}
					else
					{
						ms.Write<ulong>(obj.Handle);
					}
					break;
				default:
					throw new NotSupportedException();
			}
		}

		//Common:
		//Numdatabytes BL number of databytes
		this._writer.WriteBitLong((int)ms.Length);
		this._writer.WriteBytes(stream.GetBuffer(), 0, (int)ms.Length);

		//R2000+:
		if (this.R2000Plus)
		{
			//Cloning flag BS 280
			this._writer.WriteBitShort((short)xrecord.CloningFlags);
		}
	}
}