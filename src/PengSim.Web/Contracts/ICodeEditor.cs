using PengSim.Web.Model;

namespace PengSim.Web.Contracts;

/// <summary>Turns a parameter code into editable form fields and edited fields back into a code.</summary>
internal interface ICodeEditor
{
    /// <summary>
    /// Decodes a code into form fields, with environment values in their unit, such as a cold factor of 1.25. Throws an
    /// <see cref="ArgumentException"/>, <see cref="FormatException"/> or <see cref="OverflowException"/> when the
    /// code is malformed or its parameters are invalid.
    /// </summary>
    ParameterForm Decode(string code);

    /// <summary>
    /// Validates the fields and encodes them. Hyperparameters left off keep the kind's defaults. Throws an
    /// <see cref="ArgumentException"/> when a field is invalid, naming the problem.
    /// </summary>
    string Encode(ParameterForm form);
}
