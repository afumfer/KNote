using System.ComponentModel.DataAnnotations;
using KNote.Model.Resources;

namespace KNote.Model;

/// <summary>
/// [Required] with its message in the language of the interface (KntTexts): «Attribute {0} is required.» by default, or another text
/// of KntTexts, by its name.
/// </summary>
public sealed class KntRequiredAttribute : RequiredAttribute
{
    public KntRequiredAttribute(string resourceName = nameof(KntTexts.Validation_AttributeRequired))
    {
        ErrorMessageResourceType = typeof(KntTexts);
        ErrorMessageResourceName = resourceName;
    }
}
