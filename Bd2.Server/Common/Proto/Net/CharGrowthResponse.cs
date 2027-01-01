using System;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Bd2.Server.Common.Proto.Net;

public sealed class CharGrowthResponse : IMessage<CharGrowthResponse>, IMessage, IEquatable<CharGrowthResponse>, IDeepCloneable<CharGrowthResponse>, IBufferMessage
{
	private static readonly MessageParser<CharGrowthResponse> _parser = new MessageParser<CharGrowthResponse>(() => new CharGrowthResponse());

	private UnknownFieldSet _unknownFields;

	public const int CharInfoFieldNumber = 1;

	private CharDBInfo charInfo_;

	public const int RewardInfoBundleFieldNumber = 2;

	private RewardDBInfoBundle rewardInfoBundle_;

	public static MessageParser<CharGrowthResponse> Parser => _parser;

	MessageDescriptor IMessage.Descriptor => null;

	public CharDBInfo CharInfo
	{
		get => charInfo_;
		set => charInfo_ = value;
	}

	public RewardDBInfoBundle RewardInfoBundle
	{
		get => rewardInfoBundle_;
		set => rewardInfoBundle_ = value;
	}

	public CharGrowthResponse()
	{
	}

	public CharGrowthResponse(CharGrowthResponse other)
		: this()
	{
		charInfo_ = other.charInfo_?.Clone();
		rewardInfoBundle_ = other.rewardInfoBundle_?.Clone();
		_unknownFields = UnknownFieldSet.Clone(other._unknownFields);
	}

	public CharGrowthResponse Clone() => new CharGrowthResponse(this);

	public override bool Equals(object other) => Equals(other as CharGrowthResponse);

	public bool Equals(CharGrowthResponse other)
	{
		if (other == null)
		{
			return false;
		}
		if (other == this)
		{
			return true;
		}
		return object.Equals(CharInfo, other.CharInfo) && object.Equals(RewardInfoBundle, other.RewardInfoBundle) && object.Equals(_unknownFields, other._unknownFields);
	}

	public override int GetHashCode()
	{
		int num = 1;
		if (charInfo_ != null)
		{
			num ^= CharInfo.GetHashCode();
		}
		if (rewardInfoBundle_ != null)
		{
			num ^= RewardInfoBundle.GetHashCode();
		}
		if (_unknownFields != null)
		{
			num ^= _unknownFields.GetHashCode();
		}
		return num;
	}

	public override string ToString() => JsonFormatter.ToDiagnosticString(this);

	public void WriteTo(CodedOutputStream output) => output.WriteRawMessage(this);

	void IBufferMessage.InternalWriteTo(ref WriteContext output)
	{
		if (charInfo_ != null)
		{
			output.WriteRawTag(10);
			output.WriteMessage(CharInfo);
		}
		if (rewardInfoBundle_ != null)
		{
			output.WriteRawTag(18);
			output.WriteMessage(RewardInfoBundle);
		}
		if (_unknownFields != null)
		{
			_unknownFields.WriteTo(ref output);
		}
	}

	public int CalculateSize()
	{
		int num = 0;
		if (charInfo_ != null)
		{
			num += 1 + CodedOutputStream.ComputeMessageSize(CharInfo);
		}
		if (rewardInfoBundle_ != null)
		{
			num += 1 + CodedOutputStream.ComputeMessageSize(RewardInfoBundle);
		}
		if (_unknownFields != null)
		{
			num += _unknownFields.CalculateSize();
		}
		return num;
	}

	public void MergeFrom(CharGrowthResponse other)
	{
		if (other == null)
		{
			return;
		}
		if (other.charInfo_ != null)
		{
			if (charInfo_ == null)
			{
				CharInfo = new CharDBInfo();
			}
			CharInfo.MergeFrom(other.CharInfo);
		}
		if (other.rewardInfoBundle_ != null)
		{
			if (rewardInfoBundle_ == null)
			{
				RewardInfoBundle = new RewardDBInfoBundle();
			}
			RewardInfoBundle.MergeFrom(other.RewardInfoBundle);
		}
		_unknownFields = UnknownFieldSet.MergeFrom(_unknownFields, other._unknownFields);
	}

	public void MergeFrom(CodedInputStream input) => input.ReadRawMessage(this);

	void IBufferMessage.InternalMergeFrom(ref ParseContext input)
	{
		uint num;
		while ((num = input.ReadTag()) != 0)
		{
			switch (num)
			{
			case 10u:
				if (charInfo_ == null)
				{
					CharInfo = new CharDBInfo();
				}
				input.ReadMessage(CharInfo);
				break;
			case 18u:
				if (rewardInfoBundle_ == null)
				{
					RewardInfoBundle = new RewardDBInfoBundle();
				}
				input.ReadMessage(RewardInfoBundle);
				break;
			default:
				_unknownFields = UnknownFieldSet.MergeFieldFrom(_unknownFields, ref input);
				break;
			}
		}
	}
}
