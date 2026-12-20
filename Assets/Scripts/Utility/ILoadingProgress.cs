using System;

// Anything that loads over several frames and can report how far it has got
public interface ILoadingProgress
{
    float LoadProgress { get; }
    bool IsLoaded { get; }

    event Action<float> LoadProgressChanged;
    event Action LoadingComplete;
}
