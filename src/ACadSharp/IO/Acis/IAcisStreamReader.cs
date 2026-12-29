using ACadSharp.Acis;
using CSMath;
using System;

namespace ACadSharp.IO.Acis;

internal interface IAcisStreamReader
{
	double ReadDouble();

	int ReadEntityReferenceIndex();

	string ReadEntityType();

	T ReadEnum<T>() where T : struct, Enum;

	bool ReadFlag(string trueToken, string falseToken);

	void ReadHeader(AcisHeader header);

	int ReadInt32();

	long ReadInt64();

	bool ReadListTerminator();

	bool ReadListTerminator(out string token);

	string ReadString();

	XYZ ReadXYZ();
}