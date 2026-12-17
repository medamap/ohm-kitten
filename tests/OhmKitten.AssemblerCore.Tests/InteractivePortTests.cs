using OhmKitten.AssemblerCore.Application;
using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class InteractivePortTests
{
    [Fact]
    public void Request_uses_callback_answer_when_supplied()
    {
        InteractivePrompt? received = null;
        var port = InteractivePort.FromCallback(prompt =>
        {
            received = prompt;
            return true;
        });

        var prompt = InteractivePrompt.ForBatchErrorStop("error", new SourceLocation("main.asm", 3, 1));
        var answer = port.Request(prompt);

        Assert.True(answer);
        Assert.Equal(prompt, received);
    }

    [Fact]
    public void Request_uses_messaging_event_answer_when_no_callback_responds()
    {
        var port = new InteractivePort(InteractiveNoResponseMode.ThrowException);
        port.PromptRequested += (_, args) =>
        {
            if (args.Prompt.Kind == InteractivePromptKind.ConfirmBeforeSave)
            {
                args.Respond(false);
            }
        };

        var answer = port.Request(InteractivePrompt.ForConfirmBeforeSave("out.bin"));

        Assert.False(answer);
    }

    [Fact]
    public void Request_falls_back_to_default_answer_when_unanswered_and_mode_is_use_default()
    {
        var port = new InteractivePort(InteractiveNoResponseMode.UseDefaultAnswer);

        Assert.False(port.Request(InteractivePrompt.ForBatchErrorStop("err")));
        Assert.True(port.Request(InteractivePrompt.ForConfirmBeforeSave("out.bin")));
        Assert.True(port.Request(InteractivePrompt.ForHitKey()));
    }

    [Fact]
    public void Request_throws_when_unanswered_and_mode_is_throw_exception()
    {
        var port = new InteractivePort(InteractiveNoResponseMode.ThrowException);
        var prompt = InteractivePrompt.ForHitKey("pause");

        var ex = Assert.Throws<InteractiveNoResponseException>(() => port.Request(prompt));
        Assert.Equal(prompt, ex.Prompt);
    }

    [Fact]
    public void Request_falls_through_from_null_returning_callback_to_event()
    {
        var port = new InteractivePort(InteractiveNoResponseMode.ThrowException, _ => null);
        port.PromptRequested += (_, args) => args.Respond(true);

        var answer = port.Request(InteractivePrompt.ForBatchErrorStop("err"));

        Assert.True(answer);
    }
}
