using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace HumanFlow.Web.Components.Shared;

/// <summary>
/// <see cref="InputDate{TValue}"/> con mensajes en español. Si la fecha está incompleta o es inválida,
/// lo indica debajo del campo (los formularios no usan EditForm, así que el error no se vería).
/// </summary>
public sealed class HfInputDate<TValue> : InputDate<TValue>
{
    public const string InvalidDateMessage  = "Ingrese una fecha válida (dd/mm/aaaa).";
    public const string RequiredDateMessage = "La fecha es obligatoria.";

    private string? _parseError;

    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(ParsingErrorMessage)) ParsingErrorMessage = InvalidDateMessage;
        base.OnParametersSet();
    }

    protected override bool TryParseValueFromString(string? value, out TValue result, out string? validationErrorMessage)
    {
        var ok = base.TryParseValueFromString(value, out result, out validationErrorMessage);
        _parseError = ok ? null : string.IsNullOrWhiteSpace(value) ? RequiredDateMessage : InvalidDateMessage;
        if (!ok) validationErrorMessage = _parseError;
        return ok;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        base.BuildRenderTree(builder);
        if (_parseError is null) return;
        builder.OpenElement(100, "div");
        builder.AddAttribute(101, "class", "hf-field-error");
        builder.AddContent(102, _parseError);
        builder.CloseElement();
    }
}
