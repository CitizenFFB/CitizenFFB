# Third-party material

The [MIT license](LICENSE) applies to original CitizenFFB code and documentation. It does not cover the following third-party material.

* [Star Citizen SDK 5.0.4](https://github.com/cig-oss/starcitizen-sdk/tree/sc-5.0.4), copyright Cloud Imperium Games. The local flight.proto adapts the telemetry definitions by retaining only used fields, simplifying names and combining messages into one file. See [Developer Terms](notices/RSI-LICENSE.txt) and [notice](notices/RSI-NOTICE.txt). The upstream notice describes the SDK distribution. CitizenFFB does not ship its viewer or artwork. Keep these notices with copies. The Star Citizen integration must remain free and non-commercial under those terms.
* Ships.csv contains model identifiers and classifications derived from sources credited in the [user guide](docs/USER_GUIDE.md). Third-party data and marks remain subject to their respective rights.
* MOZA Flight SDK is optional and distributed separately by [MOZA](https://mozaracing.com/pages/sdk). Check redistribution rights before sharing any build containing its DLL.
* DirectInput access uses [SharpDX](https://github.com/sharpdx/SharpDX). Telemetry uses [gRPC for .NET](https://github.com/grpc/grpc-dotnet) and [Protocol Buffers](https://github.com/protocolbuffers/protobuf). NuGet restores dependencies separately. Review their licenses and include applicable notices before distributing compiled packages.
