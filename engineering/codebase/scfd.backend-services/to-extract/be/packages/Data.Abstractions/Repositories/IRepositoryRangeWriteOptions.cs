namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Defines independent validation and write policies for a repository range operation.</summary>
public interface IRepositoryRangeWriteOptions : IRangeValidationOptions, IRangeWriteOptions;
