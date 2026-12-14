using System.CommandLine;
using VirtualIntegrator.Cli;

var deviceOption = new Option<string>(
    aliases: ["--device", "-d"],
    description: "OpenLDV device name (e.g. LON1, LON2). Windows only.",
    getDefaultValue: () => "LON1");

var nvIndexArg = new Argument<int>("nv-index", "Network-variable index on the target node.");
var addressArg = new Argument<string>("address", "LonTalk address as 'domain/subnet/node' (e.g. 1/2/3).");
var valueArg = new Argument<string>("value", "Hex bytes to write (e.g. 'A0B1C2').");

var scan = new Command("scan", "Discover devices on the LON channel.") { deviceOption };
scan.SetHandler(LonCommands.ScanAsync, deviceOption);

var read = new Command("read", "Read a network variable.") { deviceOption, addressArg, nvIndexArg };
read.SetHandler(LonCommands.ReadAsync, deviceOption, addressArg, nvIndexArg);

var write = new Command("write", "Write a network variable.") { deviceOption, addressArg, nvIndexArg, valueArg };
write.SetHandler(LonCommands.WriteAsync, deviceOption, addressArg, nvIndexArg, valueArg);

var lon = new Command("lon", "LonTalk operations") { scan, read, write };

var sitePathArg = new Argument<string>("path", "Path to the site's `vi/` folder (or the folder containing it).");
var siteOpen = new Command("open", "Load a Circon site tree and print its structure.") { sitePathArg };
siteOpen.SetHandler((string path) => SiteCommands.Open(path), sitePathArg);

var site = new Command("site", "Site / project operations") { siteOpen };

var xifPathArg = new Argument<string>("path", "Path to a LonMark .xif file.");
var xifInfo = new Command("info", "Parse a XIF file and print device identity + variable count.") { xifPathArg };
xifInfo.SetHandler((string path) => XifCommands.Info(path), xifPathArg);
var xif = new Command("xif", "XIF (LonMark External Interface File) operations") { xifInfo };

var snvtList = new Command("list", "List seeded SNVT types.");
snvtList.SetHandler(() => SnvtCommands.List());

var snvtIndexArg = new Argument<int>("index", "SNVT index (e.g. 105 for SNVT_temp_p).");
var snvtHexArg = new Argument<string>("hex", "Raw bytes as hex, big-endian.");
var snvtDecode = new Command("decode", "Decode raw SNVT bytes into an engineering value.") { snvtIndexArg, snvtHexArg };
snvtDecode.SetHandler((int i, string h) => SnvtCommands.Decode(i, h), snvtIndexArg, snvtHexArg);

var snvt = new Command("snvt", "SNVT (Standard Network Variable Type) operations") { snvtList, snvtDecode };

var root = new RootCommand("Virtual Integrator CLI") { lon, site, xif, snvt };
return await root.InvokeAsync(args);
