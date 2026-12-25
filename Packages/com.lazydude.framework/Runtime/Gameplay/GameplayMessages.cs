using System;
using System.Collections.Generic;
using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Hears the messages of one channel until its owner is destroyed or it is stopped.</summary>
    public abstract class MessageListener : IDisposable
    {
        internal UnityEngine.Object owner;
        internal bool stopped;

        /// <summary>The channel it was asked to hear.</summary>
        public GameplayTag Channel { get; internal set; }
        /// <summary>It still hears.</summary>
        public bool IsListening => !stopped && owner;
        /// <summary>The type of message it takes.</summary>
        public abstract Type MessageType { get; }

        /// <summary>Hears nothing more, not even the rest of a message that is being sent now.</summary>
        public void Stop() { stopped = true; GameplayMessages.Forget(this); }
        void IDisposable.Dispose() => Stop();
    }

    sealed class MessageListener<T> : MessageListener
    {
        internal Action<GameplayTag, T> heard;
        public override Type MessageType => typeof(T);
    }

    /// <summary>
    /// Sends messages by gameplay tag, so that sender and listener do not have to know each other: the boss says that it
    /// died; the health bar, the music and the quest each hear it. A listener to <c>Message.Boss</c> also hears
    /// <c>Message.Boss.Died</c>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class GameplayMessages
    {
        static readonly Dictionary<GameplayTag, List<MessageListener>> channels = new Dictionary<GameplayTag, List<MessageListener>>();
        static readonly Stack<List<MessageListener>> spare = new Stack<List<MessageListener>>();

        // Static fields outlive Play Mode when the domain is not reloaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => channels.Clear();

        /// <summary>Hears the messages of a channel and of every channel below it.</summary>
        /// <param name="owner">It stops by itself when this is destroyed.</param>
        /// <param name="channel">The tag to listen to.</param>
        /// <param name="heard">Called for each message with the tag it was sent to.</param>
        public static MessageListener Listen<T>(UnityEngine.Object owner, GameplayTag channel, Action<GameplayTag, T> heard)
        {
            if (!owner) throw new ArgumentNullException(nameof(owner), "A listener needs an owner, or it would never end.");
            if (!channel.IsValid) throw new ArgumentException("Choose the channel to listen to.", nameof(channel));
            var listener = new MessageListener<T> { owner = owner, Channel = channel, heard = heard ?? throw new ArgumentNullException(nameof(heard)) };
            if (!channels.TryGetValue(channel, out var list)) channels.Add(channel, list = new List<MessageListener>());
            list.RemoveAll(l => !l.IsListening);
            list.Add(listener);
            return listener;
        }

        /// <inheritdoc cref="Listen{T}(UnityEngine.Object, GameplayTag, Action{GameplayTag, T})"/>
        public static MessageListener Listen<T>(UnityEngine.Object owner, GameplayTag channel, Action<T> heard)
        {
            if (heard == null) throw new ArgumentNullException(nameof(heard));
            return Listen<T>(owner, channel, (_, message) => heard(message));
        }

        /// <summary>Tells everyone who listens to the channel or to one of its parents, in the order they began to listen.</summary>
        public static void Send<T>(GameplayTag channel, T message)
        {
            if (!channel.IsValid) throw new ArgumentException("Choose the channel to send to.", nameof(channel));
            // Listeners may begin or stop while a message goes round; the copy keeps the round intact.
            var round = spare.Count > 0 ? spare.Pop() : new List<MessageListener>();
            foreach (var member in channel.Family)
                if (channels.TryGetValue(member, out var list)) round.AddRange(list);
            foreach (var listener in round)
            {
                if (!listener.IsListening) continue;
                if (!(listener is MessageListener<T> fitting))
                {
                    Debug.LogError($"{listener.owner.name} listens to '{listener.Channel}' for {listener.MessageType.Name}, but '{channel}' was sent with {typeof(T).Name}.", listener.owner);
                    continue;
                }
                // The mistake of one listener must not keep the message from the others.
                try { fitting.heard(channel, message); }
                catch (Exception mistake) { Debug.LogException(mistake, listener.owner); }
            }
            round.Clear();
            spare.Push(round);
        }

        internal static void Forget(MessageListener listener)
        {
            if (channels.TryGetValue(listener.Channel, out var list)) list.Remove(listener);
        }
    }
}
