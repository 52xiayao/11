using OfflineExecutor.Core.Models;
using OfflineExecutor.Scheduling;

namespace OfflineExecutor.Tests;

public class TaskDslTests
{
    [Fact]
    public void Parse_SingleLine_ProducesOneStep()
    {
        var steps = TaskDsl.Parse("t1", "file:write path=a.txt content=hello");
        var s = Assert.Single(steps);
        Assert.Equal(OperationType.File, s.OperationType);
        Assert.Equal("write", s.Action);
        Assert.Equal("a.txt", s.Get("path", ""));
        Assert.Equal("hello", s.Get("content", ""));
        Assert.Equal("t1", s.TaskId);
        Assert.Equal(0, s.Order);
    }

    [Fact]
    public void Parse_SkipsCommentsAndBlanks()
    {
        var dsl = @"
# 注释
file:write path=a content=1

# 又一段注释
system:run command=""echo hi""
";
        var steps = TaskDsl.Parse("t", dsl);
        Assert.Equal(2, steps.Count);
        Assert.Equal(0, steps[0].Order);
        Assert.Equal(1, steps[1].Order);
    }

    [Fact]
    public void Parse_QuotedValue_PreservesSpaces()
    {
        var steps = TaskDsl.Parse("t", "file:write path=a.txt content=\"Hello world from DSL\"");
        Assert.Equal("Hello world from DSL", steps[0].Get("content", ""));
    }

    [Fact]
    public void Parse_KeyEqualsQuotedValue_HandlesSpaces()
    {
        var steps = TaskDsl.Parse("t", "system:run command=\"echo 'a b' >> f.txt\"");
        Assert.Equal("echo 'a b' >> f.txt", steps[0].Get("command", ""));
    }

    [Fact]
    public void Parse_UnknownOp_Throws()
    {
        Assert.Throws<FormatException>(() => TaskDsl.Parse("t", "network:send x=1"));
    }

    [Fact]
    public void Parse_AllOperationTypes()
    {
        var dsl = @"
ui:mouse_click x=1 y=2
file:write path=a content=b
system:run command=true
api:get url=http://x
";
        var steps = TaskDsl.Parse("t", dsl);
        Assert.Equal(OperationType.Ui, steps[0].OperationType);
        Assert.Equal(OperationType.File, steps[1].OperationType);
        Assert.Equal(OperationType.System, steps[2].OperationType);
        Assert.Equal(OperationType.Api, steps[3].OperationType);
    }
}
