using System.Text;

namespace Snobol4.Common;

public partial class Executive
{
                    internal void InputFileOpen(List<Var> arguments)
    {
        // arguments[0] Identifier name
        // arguments[1] Channel name (If blank, use STDIN or STDOUT
        // arguments[2] File name   (if blank, associate with channel)
        // arguments[3] File mode   (optional) Defaults to 4 - OpenOrCreate
        // arguments[4] File share  (optional) Defaults to 3 - Read and Write

        //"input third argument is not a string" /* 113 */,
        //"inappropriate second argument for input" /* 114 */,
        //"inappropriate first argument for input" /* 115 */,
        //"inappropriate file specification for input" /* 116 */,
        //"input file cannot be read" /* 117 */,
        //"input caused file overflow" /* 202 */, NOT USED
        //"input from file caused non-recoverable error" /* 202 */, NOT USED
        //"input file record has incorrect format" /* 203 */, NOT USED
        //"input channel currently in use" /* 289 */,

        // A channel is identified by a string name
        // A channel is a logical connection between a file or device and an identifier
        // A channel can be either an input channel or an output channel, but not both
        // A channel can be associated with one file or device at a time
        // A blank channel name and a blank file name indicates standard input or standard output
        // A non-blank channel name and a blank file name indicates that the identifier is to be associated with the specified channel
        // The association between a channel and a file stream is maintained in either StreamOutputs or StreamInputs

        // An identifier can be associated with one input channel and one output channel at a time
        // An identifier can be associated with a channel for input and a different channel for output
        // Multiple identifiers can be associated with the same channel
        // Identifiers associated with the same channel are aliases for the same input or output stream
        // The relationship between an identifier and its input and output channels is maintained in the identifier's variable properties InputChannel and OutputChannel
        // A channel can be valid, but creation or the channel may fail due to security restrictions
        // Access to the file associated with channel may fail due to security restrictions

        // A file can be associated with multiple channels for input or output 

        // File mode options:
        // 1 - CreateNew:    Create new file. If file exists, throw IOException
        // 2 - Create:       Create file. If file exist, overwrite
        // 3 - Open:         Open.existing file. If file does not exist, throw FileNotFoundException
        // 4 - OpenOrCreate: If file exists, open, else create.
        // 5 - Truncate:     Open existing file and truncate to zero bytes.
        // 6 - Append:       Open existing file, and seeks the end.

        // File share options:
        // 0 - No Sharing:      Any request to open the file (by this process or another process) will fail until the file is closed.
        // 1 - Share Read:      Allows subsequent opening of the file for reading.
        //                      If this flag is not specified, any request to open the file for reading (by this process or another process) will fail until the file is closed.
        //                      However, even if this flag is specified, additional permissions might still be needed to access the file.
        // 2 - Share Writing:   Allows subsequent opening of the file for writing.
        //                      If this flag is not specified, any request to open the file for writing (by this process or another process) will fail until the file is closed.
        //                      However, even if this flag is specified, additional permissions might still be needed to access the file.
        // 3 - Share Read/Write Allows subsequent opening of the file for reading or writing.
        //                      If this flag is not specified, any request to open the file for reading or writing (by this process or another process) will fail until the file is closed.
        //                      However, even if this flag is specified, additional permissions might still be needed to access the file.
        // 4 - Allows subsequent deleting of a file.

        // the variable's name has to be a string that is not empty (115), which SPITBOL checks only where it takes the name, once the
        // unit and the file specification are read and the file is open, so a file that cannot be opened fails first (sbl -bf:
        // INPUT(ARRAY(1),'u') is 116, INPUT(ARRAY(1),1,'nofile') and INPUT('',1,'nofile') fail, INPUT('',1,'file') is 115)
        var nameIsString = arguments[0].Convert(VarType.STRING, out var identifierNameVar, out _, this);
        var name = nameIsString ? ((StringVar)identifierNameVar).Data : "";
        bool NameError()
        {
            if (name != "")
                return false;
            LogRuntimeException(115);
            return true;
        }

        // identifier name cannot be "terminal" or "TERMINAL"
        if (name is "terminal" or "TERMINAL")
        {
            LogRuntimeException(159);
            return;
        }

        // channel name has to be representable as a string
        if (!arguments[1].Convert(VarType.STRING, out _, out var channelNameStr, this))
        {
            LogRuntimeException(114);
            return;
        }

        // file name has to be a string
        if (!arguments[2].Convert(VarType.STRING, out _, out var fileNameStr, this))
        {
            LogRuntimeException(113);
            return;
        }

        IgnoreInvalidExtraArguments(arguments, (3, 1, 6), (4, 0, 4));

        // file mode has to be an integer
        if (!arguments[3].Convert(VarType.INTEGER, out _, out var fileModeObj, this))
        {
            LogRuntimeException(116);
            return;
        }

        // file share has to be an integer
        if (!arguments[4].Convert(VarType.INTEGER, out _, out var fileShareObj, this))
        {
            LogRuntimeException(116);
            return;
        }

        var channel = (string)channelNameStr;
        if (!FileSpec.TryParse((string)fileNameStr, out var fileName, out _, out var descriptor, out _, out var recordLength, out var rawLength))
        {
            LogRuntimeException(116);
            return;
        }

        // a file and the F option's descriptor are two files for one unit: error 116, as in SPITBOL (INPUT(.C, 8, 'in.txt -f0'))
        if (fileName != "" && descriptor >= 0)
        {
            LogRuntimeException(116);
            return;
        }

        var symbol = Parent.FoldCase(name);
        if (symbol != "")
            RuntimeNames.Add(symbol);
        var fileModeInt = (long)fileModeObj;
        var fileShareInt = (long)fileShareObj;

        // the file must exist, as SPITBOL's INPUT requires (a missing file fails); FileMode.Open, not
        // OpenOrCreate, which made an empty file and succeeded
        if (arguments[3] is StringVar { Data: "" })
            fileModeInt = (long)FileMode.Open;
        if (arguments[4] is StringVar { Data: "" })
            fileShareInt = 3;

        if (fileModeInt < 1 || fileModeInt > 6 || fileShareInt < 0 || fileShareInt > 4)
        {
            LogRuntimeException(116);
            return;
        }

        // If both channel and file name are blank, associate the identifier with standard input  
        if (channel == "" && fileName == "")
        {
            if (NameError())
                return;
            IdentifierTable[symbol].InputChannel = "+console-input";   // standard input, as INPUT reads it
            PredicateSuccess();
            return;
        }

        // A file name needs a channel to open it on, as in SPITBOL (error 116)
        if (fileName != "" && channel == "")
        {
            LogRuntimeException(116);
            return;
        }

        // a file named - is standard input, as in SPITBOL's osopen: the unit reads it as under the F 0 option
        if (fileName == "-")
        {
            fileName = "";
            descriptor = 0;
        }

        // No file name and the F 0 option (' -f0') reads standard input, as in SPITBOL; the unit it names is then open, so another file
        // specification for it is error 289, as for a unit a file is open on
        if (fileName == "" && descriptor == 0)
        {
            if (channel != "")
            {
                if (ConsoleInputUnits.Contains(channel) || StreamInputs.ContainsKey(channel) || StreamOutputs.ContainsKey(channel))
                {
                    LogRuntimeException(289);
                    return;
                }

                if (NameError())
                    return;
                ConsoleInputUnits.Add(channel);
            }

            if (NameError())
                return;
            IdentifierTable[symbol].InputChannel = "+console-input";
            if (rawLength > 0)
                RawLengths[symbol] = (int)Math.Min(rawLength, int.MaxValue);
            else
                RawLengths.Remove(symbol);
            // its L option cuts its own records, as in SPITBOL ('[-f0 -l4]' reads cdef of cdefgh); INPUT itself keeps 1024
            if (recordLength > 0)
                ConsoleRecordLengths[symbol] = (int)Math.Min(recordLength, int.MaxValue);
            else
                ConsoleRecordLengths.Remove(symbol);
            PredicateSuccess();
            return;
        }

        // no file specification for a unit an F 0 option opened joins it: standard input
        if (fileName == "" && (string)fileNameStr == "" && ConsoleInputUnits.Contains(channel))
        {
            if (NameError())
                return;
            IdentifierTable[symbol].InputChannel = "+console-input";
            PredicateSuccess();
            return;
        }

        if (fileName == "")
        {
            // Get the path associated with the specified channel
            var filePath = GetPathFromChannel(channel);

            // If the pathname is valid, associate the channel with the identifier
            if (filePath != "")
            {
                // a channel open for output cannot be read
                if (!StreamInputs.ContainsKey(channel))
                {
                    LogRuntimeException(117);
                    return;
                }

                // a variable is given its new channel, whatever it was associated with before, as in SPITBOL
                if (NameError())
                    return;
                IdentifierTable[symbol].InputChannel = channel;
                PredicateSuccess();
                return;
            }

            // If the pathname is not valid, return an error
            // SPITBOL gives different errors depending on whether the channel is in use for input or output
            LogRuntimeException(StreamInputs.ContainsKey(channel) ? 117 : 116);
            return;
        }

        // If the filename is not blank, thw channel cannot be in use
        if (StreamInputs.ContainsKey(channel) || StreamOutputs.ContainsKey(channel) || ConsoleInputUnits.Contains(channel))
        {
            LogRuntimeException(289);
            return;
        }

        // Create a new stream, associated it with the channel, and associate the channel with the identifier
        try
        {
            var stream = new FileStream(Path.GetFullPath(fileName), (FileMode)fileModeInt, FileAccess.Read, (FileShare)fileShareInt);
            if (name == "")
            {
                stream.Dispose();
                LogRuntimeException(115);
                return;
            }
            DropChannelReaders(channel);
            StreamInputs[channel] = stream;
            InputRecordLengths[channel] = recordLength > 0 ? (int)Math.Min(recordLength, int.MaxValue) : DefaultInputRecordLength;
            if (rawLength > 0)
                RawLengths[channel] = (int)Math.Min(rawLength, int.MaxValue);
            else
                RawLengths.Remove(channel);
            IdentifierTable[symbol].InputChannel = channel;
        }
        catch (Exception)
        {
            // SPITBOL silently takes :F on file-open failure, printing nothing and leaving &ERRTYPE as it was (sbl -bf)
            NonExceptionFailure();
            return;
        }

        PredicateSuccess();
    }

    // SPITBOL's INPUT and OUTPUT take nothing after the file specification and ignore what they are given. The arguments here are
    // .NET's (file mode, share, end-of-line mode): one that is no value of its kind is ignored as well, so that a call means what it
    // means to SPITBOL (OUTPUT(.B, 10, "B,U", "test.bin") names the file "B,U" and ignores "test.bin"); a valid one is the extension.
    private void IgnoreInvalidExtraArguments(List<Var> arguments, params (int Index, long Low, long High)[] extras)
    {
        foreach (var (index, low, high) in extras)
        {
            if (arguments[index] is StringVar { Data: "" })
                continue;
            if (!arguments[index].Convert(VarType.INTEGER, out _, out var value, this) || (long)value < low || (long)value > high)
                arguments[index] = StringVar.Null();
        }
    }

    private string GetPathFromChannel(string channel)
    {
        var filePath = "";

        if (StreamOutputs.TryGetValue(channel, out var streamWrite))
            if (streamWrite is FileStream fs)
                filePath = fs.Name;

        if (filePath != "" || !StreamInputs.TryGetValue(channel, out var streamRead))
            return filePath;

        if (streamRead is FileStream fs1)
            filePath = fs1.Name;

        return filePath;
    }

    // Reads each input-associated argument; at end of input the read fails, as in SPITBOL, and true comes
    // back with the failure already pushed as the operation's result, so the caller does not run it
    // (T[W] = 0 :S(L) ends when W's file does)
    // `skipLast`: the last argument is a target (the right of . and $), whose name is wanted and not its value, so it reads no line
    private bool InputArguments(List<Var> arguments, bool skipLast = false)
    {
        for (var i = 0; i < arguments.Count - (skipLast ? 1 : 0); ++i)
        {
            if (arguments[i].InputChannel == "")
                continue;

            arguments[i] = InputArgument(arguments[i]);
            if (!arguments[i].Succeeded)
                return true;
        }

        return false;
    }

    // &TRIM nonzero removes a record's trailing blanks and tabs, and nothing else, as SPITBOL does
    internal static string TrimRecord(string record) => record.TrimEnd(' ', '\t');

    private int _lineAfterEnd;

    // SPITBOL's line mode returns at most 1,024 characters of a record unless the L option says otherwise, and ignores the rest
    // of the line up to its end (the manual's -ln; the default of INPUT is 1,024); standard input has the default
    internal const int DefaultInputRecordLength = 1024;
    private readonly Dictionary<string, int> InputRecordLengths = [];

    // The record length an F 0 unit's L option gave the variable read through it (standard input is one channel for every such variable)
    private readonly Dictionary<string, int> ConsoleRecordLengths = [];

    // Raw mode (the R, Q and C options of INPUT): the characters an input request reads, line ends and all, by file channel, and
    // by variable for standard input. A raw read returns exactly that many characters unless the input ends first, and fails when it
    // has none; nothing is trimmed.
    private readonly Dictionary<string, int> RawLengths = [];
    private string? _consoleRawPending;

    // A record ends at a line feed alone, as in SPITBOL: a carriage return is a character of its line ("0\r\n" reads "0\r", size 2), where
    // TextReader.ReadLine also ends a line at a carriage return and drops it. The last record needs no line feed; none is read past the end
    internal static string? ReadRecord(TextReader reader)
    {
        var c = reader.Read();
        if (c < 0)
            return null;
        var record = new System.Text.StringBuilder();
        while (c >= 0 && c != '\n')
        {
            record.Append((char)c);
            c = reader.Read();
        }

        return record.ToString();
    }

    private string? ReadRaw(int length, Func<char[], int, int, int> read)
    {
        var text = new System.Text.StringBuilder();
        var buffer = new char[Math.Min(length, 65536)];
        while (text.Length < length)
        {
            var count = read(buffer, 0, Math.Min(buffer.Length, length - text.Length));
            if (count <= 0)
                break;
            text.Append(buffer, 0, count);
        }

        return text.Length == 0 ? null : text.ToString();
    }

    // Standard input in raw mode: the real input a block at a time, or, when a test hands the lines over one by one
    // (ReadLineDelegate), the lines of the rest of the input joined with their line ends
    private string? ReadConsoleRaw(int length)
    {
        if (ReadLineDelegate is null)
            return ReadRaw(length, Console.In.Read);

        if (_consoleRawPending is null)
        {
            var all = new System.Text.StringBuilder();
            while (ReadLineDelegate() is { } line)
                all.Append(line).Append('\n');
            _consoleRawPending = all.ToString();
        }

        if (_consoleRawPending.Length == 0)
            return null;
        var chunk = _consoleRawPending[..Math.Min(length, _consoleRawPending.Length)];
        _consoleRawPending = _consoleRawPending[chunk.Length..];
        return chunk;
    }

    private int InputRecordLength(string channel) =>
        InputRecordLengths.TryGetValue(channel, out var length) ? length : DefaultInputRecordLength;

    // TERMINAL reads the terminal, as SPITBOL's does, never standard input: where the process has none (/dev/tty does not open, as
    // under a pipe or a grader) the read fails, as in SPITBOL. Windows reads its console
    private StreamReader? _terminalReader;
    private bool _terminalTried;

    private TextReader? TerminalReader()
    {
        if (OperatingSystem.IsWindows())
            return Console.In;
        if (!_terminalTried)
        {
            _terminalTried = true;
            try { _terminalReader = new StreamReader(new FileStream("/dev/tty", FileMode.Open, FileAccess.Read)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _terminalReader = null; }
        }

        return _terminalReader;
    }

    private Var InputArgument(Var arg)
    {
        // &INPUT 0 turns input association off: the variable gives the value it holds and reads nothing, as in SPITBOL
        if (AmpInput == 0 && arg.InputChannel.Length > 0)
        {
            var held = arg.Clone();
            held.InputChannel = "";
            return held;
        }

        string? inputLine;
        var raw = false;

        switch (arg.InputChannel)
        {
            case "":
                return arg;

            // raw mode reads a block of characters, line ends and all, with no cut and no trim
            case "+console-input" when !Parent.BuildOptions.InputAfterEndStatement && RawLengths.TryGetValue(arg.Symbol, out var consoleRaw):
                inputLine = ReadConsoleRaw(consoleRaw);
                raw = true;
                break;

            case var channel when RawLengths.TryGetValue(channel, out var fileRaw) && StreamInputs.ContainsKey(channel):
            {
                var rawReader = ChannelReader(channel)!;
                StreamReadersBySymbol[arg.Symbol] = rawReader;
                inputLine = ReadRaw(fileRaw, rawReader.Read);
                raw = true;
                break;
            }

            case "+console-input" when Parent.BuildOptions.InputAfterEndStatement:
                // -r: INPUT reads the source lines after END, and fails after the last, never
                // falling through to stdin, as SPITBOL does
                inputLine = _lineAfterEnd < Parent.LinesAfterEnd.Count ? Parent.LinesAfterEnd[_lineAfterEnd++] : null;
                break;

            case "+console-input":
                inputLine = ReadLineDelegate is not null ? ReadLineDelegate() : ReadRecord(Console.In);
                break;

            case "+terminal-input":
                inputLine = ReadLineDelegate is not null ? ReadLineDelegate() : TerminalReader() is { } terminal ? ReadRecord(terminal) : null;
                break;

            default:
                // the channel's one reader, so a SET on the channel moves what the variable reads next
                var reader = ChannelReader(arg.InputChannel)!;
                StreamReadersBySymbol[arg.Symbol] = reader;
                inputLine = ReadRecord(reader);

                break;
        }

        if (inputLine is not null)
        {
            var limit = arg.InputChannel == "+console-input" && ConsoleRecordLengths.TryGetValue(arg.Symbol, out var own) ? own : InputRecordLength(arg.InputChannel);
            if (!raw && inputLine.Length > limit)
                inputLine = inputLine[..limit];
            var read = new StringVar(AmpTrim != 0 && !raw ? TrimRecord(inputLine) : inputLine);
            // the line read becomes the variable's value, as in SPITBOL (DUMP lists INPUT = the last line)
            if (arg.Symbol != "" && IdentifierTable.TryGetValue(arg.Symbol, out var variable) && variable.InputChannel == arg.InputChannel)
                IdentifierTable[arg.Symbol] = new StringVar(read.Data, arg.Symbol)
                {
                    InputChannel = variable.InputChannel,
                    OutputChannel = variable.OutputChannel
                };
            return read;
        }

        NonExceptionFailure();
        return new StringVar("") { Succeeded = false };
    }
}