using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Nitrogen;
namespace CSNitrogen.Preprocessing;
public sealed record DirectiveScanResult(IReadOnlyList<DirectiveRecord> Directives,IReadOnlyList<ParseIssue> Issues);
/// <summary>Scans directive boundaries, not C# declarations or expressions.</summary>
public sealed class DirectiveScanner
{
    private enum State { Normal, BlockComment, RegularString, VerbatimString, Character, DelimitedString }
    private readonly string _source;
    private readonly Version _version;
    private readonly bool _recognizeFileDirectives;
    private State _state;
    private int _opened;
    private int _delimitedEnd;
    internal List<ParseIssue> Issues {get;}=[];
    internal List<int> HistoricalWhitespace {get;}=[];
    internal bool SawToken {get;private set;}
    /// <summary>The lexical state carried into the next line (0 = normal code) and where it opened.</summary>
    internal int LineState=>(int)_state;
    internal int Opened=>_opened;
    // The string end was computed from its opening delimiter, which may precede the edit.
    internal static bool CanResume(int state) => state != (int)State.DelimitedString;
    /// <summary>Continues a scan from a line start whose carried state an earlier scan recorded.</summary>
    internal void Resume(int state,int opened){_state=(State)state;_opened=opened;}
    internal DirectiveScanner(string source, Version? version = null, bool fileBasedProgram = false)
    {
        _source = source;
        _version = version ?? new(14, 0);
        _recognizeFileDirectives = fileBasedProgram || _version.Major >= 14;
    }
    public static DirectiveScanResult Scan(string source)
    {
        ArgumentNullException.ThrowIfNull(source);var scanner=new DirectiveScanner(source);var directives=new List<DirectiveRecord>();
        foreach(var line in SourceLines.Enumerate(source))if(scanner.ScanLine(line,true) is {} directive)directives.Add(directive);
        scanner.Finish();return new(Array.AsReadOnly(directives.ToArray()),Array.AsReadOnly(scanner.Issues.ToArray()));
    }
    internal DirectiveRecord? ScanLine(SourceLine line,bool active)
    {
        bool prefix=true;
        if(!active)_state=State.Normal;
        for(int i=line.Start;i<line.End;i++)
        {
            char c=_source[i];
            if(!active)
            {
                if(IsDirectiveWhiteSpace(c)||(i==0&&c=='\uFEFF'))continue;
                return c=='#'?ReadDirective(i,line,false):null;
            }
            if(_state==State.BlockComment)
            { prefix=false;if(c=='*'&&i+1<line.End&&_source[i+1]=='/'){_state=State.Normal;i++;}continue; }
            if (_state == State.DelimitedString)
            {
                prefix = false;
                if (_delimitedEnd > line.End)
                    return null;
                i = _delimitedEnd - 1;
                _state = State.Normal;
                continue;
            }
            if(_state==State.VerbatimString)
            { prefix=false;if(c=='"'){if(i+1<line.End&&_source[i+1]=='"')i++;else _state=State.Normal;}continue; }
            if(_state is State.RegularString or State.Character)
            {
                prefix=false;if(c=='\\'){i++;continue;}
                if(c==(_state==State.RegularString?'"':'\''))_state=State.Normal;
                continue;
            }
            if(IsDirectiveWhiteSpace(c)||(i==0&&c=='\uFEFF'))
            {
                if(_version.Major<=3&&!char.IsWhiteSpace(c)&&c!='\uFEFF')HistoricalWhitespace.Add(i);
                continue;
            }
            if(c=='#')
            {
                if(!prefix)Issues.Add(new("CSN1001","A directive must be the first non-whitespace item on its line.",new(i,1),IssueCategory.Preprocessing));
                return ReadDirective(i,line,true);
            }
            prefix=false;
            if(c=='/'&&i+1<line.End)
            {
                if(_source[i+1]=='/')return null;
                if(_source[i+1]=='*'){_state=State.BlockComment;_opened=i;i++;continue;}
            }
            SawToken=true;
            bool allowRaw = _version.Major >= 11;
            if (_version.Major >= 8 && InterpolatedStringBoundary.StartsOpening(_source, i, allowRaw))
            {
                var opening = InterpolatedStringBoundary.FindOpening(_source.AsSpan(i, line.End - i), allowRaw);
                if (opening.Length != 0)
                {
                    _opened = i;
                    var (end, closed) = InterpolatedStringBoundary.FindEnd(_source, i, opening, allowRaw);
                    if (!closed)
                        Issues.Add(Unterminated(end));
                    if (end > line.End)
                    {
                        _delimitedEnd = end;
                        _state = State.DelimitedString;
                        return null;
                    }
                    i = end - 1;
                    continue;
                }
            }
            if(c=='@'&&i+1<line.End&&_source[i+1]=='"'){_state=State.VerbatimString;_opened=i;i++;}
            else if(c=='"'){_state=State.RegularString;_opened=i;}
            else if(c=='\''){_state=State.Character;_opened=i;}
        }
        if(_state is State.RegularString or State.Character)
        { Issues.Add(Unterminated(line.End));_state=State.Normal; }
        return null;
    }
    private DirectiveRecord ReadDirective(int hash,SourceLine line,bool active)
    {
        int i = hash + 1;
        if (_recognizeFileDirectives && i < line.End && _source[i] is ':' or '!')
            return new(_source[i].ToString(), _source[(i + 1)..line.End], new(hash, line.End - hash), i + 1, line.Number, active);

        while(i<line.End&&IsDirectiveWhiteSpace(_source[i]))i++;
        int start=i;
        while(i<line.End)
        {
            if(IsDirectiveNamePart(_source[i]))
            {
                i++;
                continue;
            }
            // In CSharp7 a supplementary identifier part extends the directive name.
            // It cannot start an argument without a separator.
            if(_version.Major!=7 || i+1>=line.End || !char.IsSurrogatePair(_source[i],_source[i+1]) ||
                !CSharp2UnicodeTables.IsPart(char.ConvertToUtf32(_source[i],_source[i+1])))
                break;
            i+=2;
        }
        string kind=_source[start..i];
        bool separated=i<line.End&&IsDirectiveWhiteSpace(_source[i]);
        if(_version.Major<=6 || kind=="pragma" && _version>=new Version(2,0))
        {
            bool requires=kind is "if" or "elif" or "define" or "undef" or "line" || kind=="pragma" && i<line.End;
            bool message=kind is "error" or "warning" or "region" or "endregion";
            if(!separated && (requires || (message && i<line.End)))
                Issues.Add(new("CSN1001","Whitespace is required before this directive argument.",new(i,0),IssueCategory.Preprocessing));
        }
        while(i<line.End&&IsDirectiveWhiteSpace(_source[i]))i++;
        return new(kind,_source[i..line.End],new(hash,line.End-hash),i,line.Number,active);
    }
    private bool IsDirectiveWhiteSpace(char c) => _version.Major >= 10
        ? DirectiveArguments.IsModernWhiteSpace(c)
        : UnicodePolicy.IsWhiteSpace(c, _version);

    private bool IsDirectiveNamePart(char c)=>c=='\\'||UnicodePolicy.IsPart(c,_version);
    private ParseIssue Unterminated(int end)=>new("CSN1002","Unterminated string, character, or block comment.",new(_opened,end-_opened),IssueCategory.Syntax);
    internal void Finish(){if(_state is not (State.Normal or State.DelimitedString))Issues.Add(Unterminated(_source.Length));}
}
