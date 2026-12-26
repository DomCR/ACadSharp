using ACadSharp.Entities;
using ACadSharp.Tables;
using ACadSharp.XData;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Common;

public class CadObjectTestUtils
{
	public static void AssertClone(CadObject original, CadObject clone)
	{
		//Assert clone
		Assert.False(original.Equals(clone));
		Assert.True(0 == clone.Handle);
		Assert.Null(clone.Document);

		AssertExtendedDataClone(original, clone);
	}

	public static void AssertExtendedDataClone(CadObject original, CadObject clone)
	{
		Assert.NotSame(original.ExtendedData, clone.ExtendedData);
		Assert.Same(clone, clone.ExtendedData.Owner);
		Assert.Equal(original.ExtendedData.Count(), clone.ExtendedData.Count());

		foreach (var item in original.ExtendedData)
		{
			Assert.True(clone.ExtendedData.TryGet(item.Key.Name, out ExtendedData cloneData));
			Assert.NotSame(item.Value, cloneData);
			Assert.Equal(item.Value.Records.Count, cloneData.Records.Count);

			for (int i = 0; i < item.Value.Records.Count; i++)
			{
				ExtendedDataRecord expected = item.Value.Records[i];
				ExtendedDataRecord actual = cloneData.Records[i];

				Assert.NotSame(expected, actual);
				Assert.IsType(expected.GetType(), actual);
				Assert.Equal(expected.Code, actual.Code);

				if (expected.RawValue is byte[] expectedBytes)
				{
					Assert.NotSame(expectedBytes, actual.RawValue);
					Assert.Equal(expectedBytes, (byte[])actual.RawValue);
				}
				else
				{
					Assert.Equal(expected.RawValue, actual.RawValue);
				}
			}
		}
	}

	public static void AssertEntityClone(Entity original, Entity clone)
	{
		AssertClone(original, clone);

		Assert.Equal(original.LineTypeScale, clone.LineTypeScale);

		//Assert clone
		AssertTableEntryClone(original.Layer, clone.Layer);
		AssertTableEntryClone(original.LineType, clone.LineType);
	}

	public static void AssertTableEntryClone(TableEntry original, TableEntry clone)
	{
		AssertClone(original, clone);

		//Assert clone
		Assert.True(clone.Name == original.Name);
		Assert.True(clone.Flags == original.Flags);
	}

	public static void AssertEntityCollection<T>(CadObjectCollection<T> original, CadObjectCollection<T> clone)
		where T : Entity
	{
		Assert.NotEmpty(original);
		for (int i = 0; i < original.Count; i++)
		{
			CadObjectTestUtils.AssertEntityClone(original[i], clone[i]);
		}
	}
}
