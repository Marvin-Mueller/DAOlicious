using System.Globalization;
using DAOlicious.Web.Components.UI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

#pragma warning disable BL0006 // Only the render tree knows the handler behind a tick.

/// <summary>Keeps the app's recipe page alive between two parameter sets, as the app does, and taps its ticks.</summary>
internal sealed class TickingRenderer(IServiceProvider services) : StaticHtmlRenderer(services, NullLoggerFactory.Instance)
{
    private readonly Host _host = new();
    private int? _id;

    public Task ShowAsync(Dictionary<string, object?> parameters) => Dispatcher.InvokeAsync(async () =>
    {
        _host.Content = builder =>
        {
            builder.OpenComponent<RecipeContent>(0);
            foreach (var (name, value) in parameters)
            {
                builder.AddComponentParameter(1, name, value);
            }

            builder.CloseComponent();
        };
        _id ??= AssignRootComponentId(_host);
        await RenderRootComponentAsync(_id.Value, ParameterView.Empty);
    });

    /// <summary>The ingredient lines' boxes by line: ticked, and the handler of a tap.</summary>
    public Dictionary<int, (bool Ticked, ulong Tap)> Boxes()
    {
        Dictionary<int, (bool, ulong)> boxes = [];
        Collect(_id!.Value, boxes, []);
        return boxes;
    }

    /// <summary>The steps' boxes in order; they have no key of their own.</summary>
    public List<(bool Ticked, ulong Tap)> Steps()
    {
        List<(bool, ulong)> steps = [];
        Collect(_id!.Value, [], steps);
        return steps;
    }

    public int[] TickedSteps() => [.. Steps().Index().Where(s => s.Item.Ticked).Select(s => s.Index)];

    public Task TickStepAsync(int step) =>
        Dispatcher.InvokeAsync(() => DispatchEventAsync(Steps()[step].Tap, null, new ChangeEventArgs { Value = true }));

    public int[] Ticked() => [.. Boxes().Where(b => b.Value.Ticked).Select(b => b.Key).Order()];

    public Task TickAsync(int line) =>
        Dispatcher.InvokeAsync(() => DispatchEventAsync(Boxes()[line].Tap, null, new ChangeEventArgs { Value = true }));

    private void Collect(int component, Dictionary<int, (bool, ulong)> boxes, List<(bool, ulong)> steps)
    {
        var frames = GetCurrentRenderTreeFrames(component);
        for (var i = 0; i < frames.Count; i++)
        {
            var frame = frames.Array[i];
            if (frame.FrameType == RenderTreeFrameType.Component)
            {
                Collect(frame.ComponentId, boxes, steps);
            }
            else if (frame is { FrameType: RenderTreeFrameType.Element, ElementName: "input" })
            {
                var attributes = frames.Array.Skip(i + 1).Take(frame.ElementSubtreeLength - 1)
                    .Where(f => f.FrameType == RenderTreeFrameType.Attribute).ToDictionary(f => f.AttributeName);
                var box = (attributes.TryGetValue("checked", out var on) && on.AttributeValue is true, attributes["onchange"].AttributeEventHandlerId);
                if (attributes.TryGetValue("data-check-key", out var key))
                {
                    boxes[int.Parse(key.AttributeValue.ToString()!, CultureInfo.InvariantCulture)] = box;
                }
                else
                {
                    steps.Add(box);
                }
            }
        }
    }

    private sealed class Host : ComponentBase
    {
        public RenderFragment? Content { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Content);
    }
}
