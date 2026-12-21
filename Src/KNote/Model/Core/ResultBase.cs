using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KNote.Model;

public abstract class ResultBase
{
    #region Properties


    private List<string> _listErrorMessage;
    private List<string> _errorCodes = new();
    public List<string> ListErrorMessage
    {
        get { return  _listErrorMessage.Select( err => err).ToList(); }
        // A setter (not just AddErrorMessage/AddListErrorMessage) is what makes this round-trip
        // through System.Text.Json: a getter-only property is skipped on deserialization, so a
        // Result read back from an HTTP response body always had an empty _listErrorMessage - IsValid
        // came back true regardless of what the server actually sent. ErrorMessage/IsValid stay
        // getter-only and derived, so they're automatically correct on whichever side (server after
        // AddErrorMessage, or client after this setter runs) reads them.
        set { _listErrorMessage = value ?? new List<string>(); }
    }
    
    /// <summary>The codes (KntErrorCodes) of the errors that the code tells apart; with a setter, so that they go through System.Text.Json too.</summary>
    public List<string> ErrorCodes
    {
        get { return _errorCodes.ToList(); }
        set { _errorCodes = value ?? new List<string>(); }
    }

    public string ErrorMessage {
        get { return string.Join(" ", _listErrorMessage); }            
    }

    public virtual bool IsValid
    {
        get { return (_listErrorMessage.Count == 0); }
    }

    /// <summary>
    /// True when the operation wasn't run because the current user lacks the role it requires (see
    /// KntServiceBase.ExecuteCommand). IsValid is false as well, with the reason in ErrorMessage; this
    /// flag only tells that case apart, e.g. to stop a batch of operations at the first refusal.
    /// </summary>
    public bool NotAuthorized { get; set; }

    #endregion

    #region Constructor

    public ResultBase()
    {
        _listErrorMessage = new List<string>();            
    }

    #endregion 

    #region Methods

    public void AddErrorMessage(string errorMessage)
    {
        _listErrorMessage.Add(errorMessage);
    }

    public void AddListErrorMessage(IEnumerable<string> listErrorMessage)
    {
        foreach(var errMsg in listErrorMessage)
            _listErrorMessage.Add(errMsg);
    }

    /// <summary>An error that the code tells apart: its code (KntErrorCodes) and its message, in the language of the interface.</summary>
    public void AddError(string code, string errorMessage)
    {
        _errorCodes.Add(code);
        _listErrorMessage.Add(errorMessage);
    }

    /// <summary>The errors of another result: its messages and its codes.</summary>
    public void AddErrors(ResultBase other)
    {
        if (other == null)
            return;
        _listErrorMessage.AddRange(other._listErrorMessage);
        _errorCodes.AddRange(other._errorCodes);
    }

    public bool HasError(string code) => _errorCodes.Contains(code);

    #endregion
}
