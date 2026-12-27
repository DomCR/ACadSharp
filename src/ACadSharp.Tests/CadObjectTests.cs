using System;
using Xunit;
using ACadSharp.Tests.Common;
using ACadSharp.Entities;
using ACadSharp.Entities.Tangent;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp.Tests;

public class CadObjectTests
{
	public static readonly TheoryData<Type> ACadTypes = new TheoryData<Type>();

	static CadObjectTests()
	{
		foreach (Type item in DataFactory.GetTypes<CadObject>())
		{
			if (item == typeof(UnknownEntity) 
				|| item == typeof(PdfUnderlay) 
				|| item == typeof(UnknownNonGraphicalObject)
				|| typeof(TchEntity).IsAssignableFrom(item))
			{
				continue;
			}

			if (item.IsAbstract)
			{
				continue;
			}

			ACadTypes.Add(item);
		}
	}

	[Fact]
	public void CleanReactorsTest()
	{
		Line main = new Line();
		Line line = new Line();
		CadDocument doc = new CadDocument();

		Assert.NotNull(main.Reactors);
		Assert.Empty(main.Reactors);

		doc.Entities.Add(main);
		doc.Entities.Add(line);
		Point point = new Point();
		main.AddReactor(point);
		main.AddReactor(line);

		Assert.Contains(point, main.Reactors);
		Assert.True(main.Reactors.Count() == 2);

		main.CleanReactors();
		Assert.NotEmpty(main.Reactors);
		Assert.True(main.Reactors.Count() == 1);

		doc.Entities.Remove(main);
		Assert.Empty(main.Reactors);
	}

	[Theory]
	[MemberData(nameof(ACadTypes))]
	public void ExtendedDataCloneTest(Type t)
	{
		CadObject cadObject = Factory.CreateObject(t);

		if (cadObject == null)
		{
			return;
		}

		List<ExtendedDataRecord> records = new();
		records.Add(new ExtendedDataControlString(false));
		records.Add(new ExtendedDataInteger16(5));
		records.Add(new ExtendedDataInteger32(33));
		records.Add(new ExtendedDataString("my extended data string"));
		records.Add(new ExtendedDataBinaryChunk(new byte[] { 1, 2, 3, 4 }));
		records.Add(new ExtendedDataControlString(true));

		cadObject.ExtendedData.Add(new AppId("hello"), records);
		cadObject.ExtendedData.Add(new AppId("empty"));

		CadObject clone = (CadObject)cadObject.Clone();

		CadObjectTestUtils.AssertClone(cadObject, clone);
		Assert.Equal(2, clone.ExtendedData.Count());
		Assert.True(clone.ExtendedData.ContainsKeyName("hello"));
		Assert.True(clone.ExtendedData.ContainsKeyName("empty"));
		Assert.Empty(clone.ExtendedData.Get("empty").Records);
		Assert.Equal(records.Count, clone.ExtendedData.Get("hello").Records.Count);
	}

	[Theory]
	[MemberData(nameof(ACadTypes))]
	public void ExtendedDataCloneIsIndependentTest(Type t)
	{
		CadObject cadObject = Factory.CreateObject(t);

		if (cadObject == null)
		{
			return;
		}

		ExtendedDataString text = new ExtendedDataString("original");
		byte[] bytes = new byte[] { 1, 2, 3 };
		ExtendedDataBinaryChunk chunk = new ExtendedDataBinaryChunk(bytes);
		cadObject.ExtendedData.Add("app", new ExtendedData(new ExtendedDataRecord[] { text, chunk }));

		CadObject clone = (CadObject)cadObject.Clone();

		// Modify the original after cloning
		text.Value = "modified";
		bytes[0] = 99;
		cadObject.ExtendedData.Add("another");
		cadObject.ExtendedData.Get("app").Records.Add(new ExtendedDataInteger16(1));

		Assert.Single(clone.ExtendedData);
		ExtendedData cloneData = clone.ExtendedData.Get("app");
		Assert.Equal(2, cloneData.Records.Count);
		Assert.Equal("original", ((ExtendedDataString)cloneData.Records[0]).Value);
		Assert.Equal(new byte[] { 1, 2, 3 }, ((ExtendedDataBinaryChunk)cloneData.Records[1]).Value);
	}

	[Fact]
	public void ExtendedDataCloneInDocumentTest()
	{
		CadDocument doc = new CadDocument();
		Line line = new Line();
		doc.Entities.Add(line);
		line.ExtendedData.Add("app", new ExtendedData(new ExtendedDataRecord[] { new ExtendedDataString("value") }));

		Line clone = (Line)line.Clone();

		Assert.Null(clone.Document);
		Assert.True(clone.ExtendedData.TryGet("app", out ExtendedData data));
		Assert.Equal("value", ((ExtendedDataString)Assert.Single(data.Records)).Value);
		Assert.DoesNotContain(clone.ExtendedData, e => doc.AppIds.TryGetValue(e.Key.Name, out AppId existing) && ReferenceEquals(existing, e.Key));

		CadObjectTestUtils.AssertClone(line, clone);
	}

	[Fact]
	public void CreateExtendedDictionaryTest()
	{
		CadObject obj = new Line();
		obj.CreateExtendedDictionary();

		Assert.NotNull(obj.XDictionary);
		Assert.Empty(obj.XDictionary);
	}
}