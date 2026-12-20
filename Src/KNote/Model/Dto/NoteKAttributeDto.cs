using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using KNote.Model.Resources;

namespace KNote.Model.Dto;

public class NoteKAttributeDto : NoteKAttributeInfoDto
{
    public string Name { get; set; }

    public string Description { get; set; }
    public EnumKAttributeDataType KAttributeDataType { get; set; }
    public Guid? KAttributeNoteTypeId { get; set; }
    public bool RequiredValue { get; set; }
    public int Order { get; set; }
    public string Script { get; set; }
    public bool Disabled { get; set; }

    // For view        
    public string ValueString { get; set; }        
    public DateTime? ValueDateTime { get; set; }        
    public int? ValueInt { get; set; }        
    public double? ValueDouble { get; set; }        
    public bool ValueBool { get; set; }        
    public string ValueTabulate { get; set; }        
    public string ValueTags { get; set; }

    public List<KAttributeTabulatedValueDto> TabulatedValues = new List<KAttributeTabulatedValueDto>();
    public List<MultiSelectListDto> TagsValues = new List<MultiSelectListDto>();

    // The values to choose from (TabulatedValues) are not data of the note: reading them (the Web reads them when it shows the
    // attributes, and they arrive changed from the JSON) made the note look changed, and leaving asked to lose changes that
    // were never made. Only the attribute's own value counts.
    public override bool IsDirty(bool incluideChildsChek = true) => base.IsDirty(false);

    #region Validations

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var results = new List<ValidationResult>();

        // ---
        // Capture the validations implemented with attributes.
        // ---            

        //Validator.TryValidateProperty(this.Name,
        //   new ValidationContext(this, null, null) { MemberName = "Name" },
        //   results);

        //----
        // Specific validations
        //----

        //Check datatypes
        if (!string.IsNullOrEmpty(Value))
        {
            switch (KAttributeDataType)
            {
                case EnumKAttributeDataType.Int:
                    int outputInt;
                    if (!int.TryParse(Value, out outputInt))
                        results.Add(new ValidationResult
                            (KntTexts.NoteKAttribute_TheValueMustBeIntegerType
                            , new[] { "Value" }));
                    break;
                case EnumKAttributeDataType.Double:
                    double outputDbl;
                    if (!double.TryParse(Value, out outputDbl))
                        results.Add(new ValidationResult
                         (KntTexts.NoteKAttribute_TheValueMustBeDoubleType
                         , new[] { "Value" }));
                    break;
                case EnumKAttributeDataType.DateTime:
                    DateTime outputDateTime;
                    if (!DateTime.TryParse(Value, out outputDateTime))
                        results.Add(new ValidationResult
                         (KntTexts.NoteKAttribute_TheValueMustBeDateTime
                         , new[] { "Value" }));
                    break;
                case EnumKAttributeDataType.Bool:
                    bool outputBool;
                    if (!bool.TryParse(Value, out outputBool))
                        results.Add(new ValidationResult
                         (KntTexts.NoteKAttribute_TheValueMustBeBooleanType
                         , new[] { "Value" }));
                    break;
                default:
                    break;
            }
        }

        if (RequiredValue && string.IsNullOrEmpty(Value))
            results.Add(new ValidationResult
                     (KntTexts.NoteKAttribute_ValueIsRequired
                     , new[] { "Value" }));

        // ---
        // Return List<ValidationResult>()
        // ---           

        return results;
    }


    #endregion

}