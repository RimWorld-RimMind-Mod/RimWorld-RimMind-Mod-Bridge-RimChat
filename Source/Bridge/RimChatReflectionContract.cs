using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using RimMind.Application.Features.Bridges;

namespace RimMind.Bridge.RimChat.Bridge
{
    /// <summary>
    /// Centralized, version-resilient reflection contracts for RimChat diplomacy and RPG archive types.
    /// Binds public/non-public fields or properties once per runtime type and reports structured
    /// schema-mismatch diagnostics via <see cref="ReflectionAccessor.WarnOnce"/>.
    /// </summary>
    internal static class RimChatReflectionContract
    {
        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
        private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly ConcurrentDictionary<Type, DiplomacySessionBinding> DiplomacySessionCache =
            new ConcurrentDictionary<Type, DiplomacySessionBinding>();
        private static readonly ConcurrentDictionary<Type, DiplomacyMessageBinding> DiplomacyMessageCache =
            new ConcurrentDictionary<Type, DiplomacyMessageBinding>();
        private static readonly ConcurrentDictionary<Type, RpgArchiveBinding> RpgArchiveCache =
            new ConcurrentDictionary<Type, RpgArchiveBinding>();
        private static readonly ConcurrentDictionary<Type, RpgSessionBinding> RpgSessionCache =
            new ConcurrentDictionary<Type, RpgSessionBinding>();
        private static readonly ConcurrentDictionary<Type, RpgTurnBinding> RpgTurnCache =
            new ConcurrentDictionary<Type, RpgTurnBinding>();

        internal static void ClearCaches()
        {
            DiplomacySessionCache.Clear();
            DiplomacyMessageCache.Clear();
            RpgArchiveCache.Clear();
            RpgSessionCache.Clear();
            RpgTurnCache.Clear();
        }

        internal static IList? ReadDiplomacySessions(object manager, out bool contractMismatch)
        {
            contractMismatch = false;
            var accessor = RimChatApiShim.Accessor;
            var reader = FindMemberReader(accessor, manager.GetType(), new[] { "dialogueSessions", "DialogueSessions" }, AnyInstance);
            if (reader == null)
            {
                contractMismatch = true;
                accessor.WarnOnce(
                    "contract:diplomacy_sessions",
                    $"[RimMind-Bridge-RimChat] RimChat contract mismatch on {manager.GetType().FullName}: missing 'dialogueSessions' member; disabling diplomacy pull.");
                return null;
            }
            return reader(manager) as IList;
        }

        internal static DiplomacySessionBinding GetDiplomacySessionBinding(Type type)
            => DiplomacySessionCache.GetOrAdd(type, ResolveDiplomacySession);

        internal static DiplomacyMessageBinding GetDiplomacyMessageBinding(Type type)
            => DiplomacyMessageCache.GetOrAdd(type, ResolveDiplomacyMessage);

        internal static IDictionary? ReadRpgArchiveCache(object manager, out bool contractMismatch)
        {
            contractMismatch = false;
            var accessor = RimChatApiShim.Accessor;
            var reader = FindMemberReader(accessor, manager.GetType(), new[] { "_archiveCache", "ArchiveCache" }, AnyInstance);
            if (reader == null)
            {
                contractMismatch = true;
                accessor.WarnOnce(
                    "contract:rpg_archive_cache",
                    $"[RimMind-Bridge-RimChat] RimChat contract mismatch on {manager.GetType().FullName}: missing '_archiveCache' member; disabling RPG pull.");
                return null;
            }
            return reader(manager) as IDictionary;
        }

        internal static RpgArchiveBinding GetRpgArchiveBinding(Type type)
            => RpgArchiveCache.GetOrAdd(type, ResolveRpgArchive);

        internal static RpgSessionBinding GetRpgSessionBinding(Type type)
            => RpgSessionCache.GetOrAdd(type, ResolveRpgSession);

        internal static RpgTurnBinding GetRpgTurnBinding(Type type)
            => RpgTurnCache.GetOrAdd(type, ResolveRpgTurn);

        internal static void WarnContractMismatch(string key, Type offendingType, string expectedMembers)
        {
            RimChatApiShim.Accessor.WarnOnce(
                key,
                $"[RimMind-Bridge-RimChat] RimChat contract mismatch on {offendingType.FullName}: expected {expectedMembers}; disabling context pull.");
        }

        private static DiplomacySessionBinding ResolveDiplomacySession(Type type)
        {
            var accessor = RimChatApiShim.Accessor;
            var faction = FindMemberReader(accessor, type, new[] { "faction", "Faction" }, PublicInstance);
            var messages = FindMemberReader(accessor, type, new[] { "messages", "Messages" }, PublicInstance);
            return new DiplomacySessionBinding(faction, messages);
        }

        private static DiplomacyMessageBinding ResolveDiplomacyMessage(Type type)
        {
            var accessor = RimChatApiShim.Accessor;
            var sender = FindMemberReader(accessor, type, new[] { "sender", "Sender" }, PublicInstance);
            var message = FindMemberReader(accessor, type, new[] { "message", "Message", "content", "Content" }, PublicInstance);
            var isPlayer = FindMemberReader(accessor, type, new[] { "isPlayer", "IsPlayer" }, PublicInstance);
            return new DiplomacyMessageBinding(sender, message, isPlayer);
        }

        private static RpgArchiveBinding ResolveRpgArchive(Type type)
        {
            var accessor = RimChatApiShim.Accessor;
            var pawnLoadId = FindMemberReader(accessor, type, new[] { "PawnLoadId", "pawnLoadId" }, PublicInstance);
            var sessions = FindMemberReader(accessor, type, new[] { "Sessions", "sessions" }, PublicInstance);
            return new RpgArchiveBinding(pawnLoadId, sessions);
        }

        private static RpgSessionBinding ResolveRpgSession(Type type)
        {
            var accessor = RimChatApiShim.Accessor;
            var turns = FindMemberReader(accessor, type, new[] { "Turns", "turns" }, PublicInstance);
            return new RpgSessionBinding(turns);
        }

        private static RpgTurnBinding ResolveRpgTurn(Type type)
        {
            var accessor = RimChatApiShim.Accessor;
            var isPlayer = FindMemberReader(accessor, type, new[] { "IsPlayer", "isPlayer" }, PublicInstance);
            var speaker = FindMemberReader(accessor, type, new[] { "SpeakerName", "speakerName", "Speaker" }, PublicInstance);
            var text = FindMemberReader(accessor, type, new[] { "Text", "text", "Content", "Message" }, PublicInstance);
            return new RpgTurnBinding(isPlayer, speaker, text);
        }

        private static Func<object, object?>? FindMemberReader(
            ReflectionAccessor accessor,
            Type type,
            string[] names,
            BindingFlags flags)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                var field = accessor.GetCachedField(type, name, flags, warnIfMissing: false);
                if (field != null)
                    return instance => field.GetValue(instance);

                var prop = accessor.GetCachedProperty(type, name, flags, warnIfMissing: false);
                if (prop != null && prop.CanRead && prop.GetIndexParameters().Length == 0)
                    return instance => prop.GetValue(instance);
            }
            return null;
        }

        internal sealed class DiplomacySessionBinding
        {
            private readonly Func<object, object?>? _faction;
            private readonly Func<object, object?>? _messages;

            public DiplomacySessionBinding(Func<object, object?>? faction, Func<object, object?>? messages)
            {
                _faction = faction;
                _messages = messages;
            }

            public bool IsValid => _faction != null && _messages != null;
            public object? ReadFaction(object session) => _faction?.Invoke(session);
            public IList? ReadMessages(object session) => _messages?.Invoke(session) as IList;
        }

        internal sealed class DiplomacyMessageBinding
        {
            private readonly Func<object, object?>? _sender;
            private readonly Func<object, object?>? _message;
            private readonly Func<object, object?>? _isPlayer;

            public DiplomacyMessageBinding(
                Func<object, object?>? sender,
                Func<object, object?>? message,
                Func<object, object?>? isPlayer)
            {
                _sender = sender;
                _message = message;
                _isPlayer = isPlayer;
            }

            public bool IsValid => _sender != null && _message != null;
            public string ReadSender(object msg) => _sender?.Invoke(msg)?.ToString() ?? "?";
            public string ReadMessage(object msg) => _message?.Invoke(msg)?.ToString() ?? string.Empty;
            public bool ReadIsPlayer(object msg) => _isPlayer?.Invoke(msg) is bool b && b;
        }

        internal sealed class RpgArchiveBinding
        {
            private readonly Func<object, object?>? _pawnLoadId;
            private readonly Func<object, object?>? _sessions;

            public RpgArchiveBinding(Func<object, object?>? pawnLoadId, Func<object, object?>? sessions)
            {
                _pawnLoadId = pawnLoadId;
                _sessions = sessions;
            }

            public bool HasPawnLoadId => _pawnLoadId != null;
            public bool HasSessions => _sessions != null;
            public object? ReadPawnLoadId(object archive) => _pawnLoadId?.Invoke(archive);
            public IList? ReadSessions(object archive) => _sessions?.Invoke(archive) as IList;
        }

        internal sealed class RpgSessionBinding
        {
            private readonly Func<object, object?>? _turns;

            public RpgSessionBinding(Func<object, object?>? turns) => _turns = turns;

            public bool IsValid => _turns != null;
            public IList? ReadTurns(object session) => _turns?.Invoke(session) as IList;
        }

        internal sealed class RpgTurnBinding
        {
            private readonly Func<object, object?>? _isPlayer;
            private readonly Func<object, object?>? _speaker;
            private readonly Func<object, object?>? _text;

            public RpgTurnBinding(
                Func<object, object?>? isPlayer,
                Func<object, object?>? speaker,
                Func<object, object?>? text)
            {
                _isPlayer = isPlayer;
                _speaker = speaker;
                _text = text;
            }

            public bool IsValid => _text != null;
            public bool ReadIsPlayer(object turn) => _isPlayer?.Invoke(turn) is bool b && b;
            public string ReadSpeaker(object turn) => _speaker?.Invoke(turn)?.ToString() ?? "?";
            public string ReadText(object turn) => _text?.Invoke(turn)?.ToString() ?? string.Empty;
        }
    }
}
