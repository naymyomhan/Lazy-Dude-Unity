using UnityEngine;

namespace LazyDude
{
    /// <summary>What a SavedObject asks its components. Implement <see cref="ISaved{TState}"/>, not this one.</summary>
    public interface ISaved
    {
        /// <summary>Name of its part in the save file. Keep the old name here when the class is renamed.</summary>
        string SaveKey => GetType().Name;
        /// <summary>The state as text.</summary>
        string Write();
        /// <summary>Takes the state from text.</summary>
        void Read(string json);
    }

    /// <summary>
    /// A component whose state goes into save games. It has to sit on or below a SavedObject.
    /// </summary>
    /// <typeparam name="TState">A small [Serializable] class with public fields of what has to be remembered. A field that
    /// an old save does not have keeps the value of its initializer.</typeparam>
    public interface ISaved<TState> : ISaved where TState : class, new()
    {
        /// <summary>The state now.</summary>
        TState Save();
        /// <summary>Takes a state over. Called after every Start of a scene that was just opened.</summary>
        void Load(TState state);

        string ISaved.Write() => JsonUtility.ToJson(Save());
        void ISaved.Read(string json)
        {
            var state = new TState();
            JsonUtility.FromJsonOverwrite(json, state);
            Load(state);
        }
    }
}
