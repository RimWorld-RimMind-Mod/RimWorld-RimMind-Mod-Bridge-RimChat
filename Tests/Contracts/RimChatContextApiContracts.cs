using System.Collections;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using RimMind.Application.Common.Interfaces.Context;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Models.Context;
using RimMind.Bridge.RimChat.Bridge;
using RimMind.Bridge.RimChat.Detection;
using RimMind.Bridge.RimChat.Settings;
using RimMind.Presentation.Api;
using RimMind.Testing;
using Xunit;

namespace RimMind.Bridge.RimChat.Tests.Contracts
{
    [Collection("RimChat contracts")]
    public sealed class RimChatContextApiContracts
    {
        [Fact]
        public void Context_exposure_preserves_registration_and_owner_metadata()
        {
            ContractCaseRunner.Run(
                ("inactive dependency registers no context", () =>
                {
                    ResetContext(active: false);

                    var bridge = new ContextPullBridge();
                    bridge.Register();

                    Assert.False(bridge.IsRegistered);
                    Assert.Empty(RimMindAPI.Context.ContextKeys.GetAll());
                }),
                ("enabled diplomacy and RPG histories register both public keys", () =>
                {
                    var settings = ResetContext(active: true);
                    settings.enableContextPull = true;
                    settings.pullDiplomacyHistory = true;
                    settings.pullRpgHistory = true;

                    var bridge = new ContextPullBridge();
                    bridge.Register();

                    Assert.True(bridge.IsRegistered);
                    Assert.Equal("context_pull", bridge.Id);
                    Assert.Equal("RimMindBridgeRimChat", bridge.OwnerModId);
                    Assert.Collection(
                        RimMindAPI.Context.ContextKeys.GetAll(),
                        meta =>
                        {
                            Assert.Equal("rimchat_diplomacy", meta.Key);
                            Assert.Equal("RimMindBridgeRimChat", meta.OwnerMod);
                        },
                        meta =>
                        {
                            Assert.Equal("rimchat_rpg_history", meta.Key);
                            Assert.Equal("RimMindBridgeRimChat", meta.OwnerMod);
                        });

                    // Explicit scenario relevance prevents chat logs from bleeding at default 0.5f into unrelated scenarios
                    Assert.Equal(0.75f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.AdvisorDecision, ContextPullBridge.DiplomacyHistoryKey), 2);
                    Assert.Equal(0.10f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.Memory, ContextPullBridge.DiplomacyHistoryKey), 2);
                    Assert.Equal(0.15f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.Personality, ContextPullBridge.DiplomacyHistoryKey), 2);
                    Assert.Equal(0.85f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.Dialogue, ContextPullBridge.RpgHistoryKey), 2);
                    Assert.Equal(0.05f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.Storyteller, ContextPullBridge.RpgHistoryKey), 2);
                    Assert.Equal(0.10f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.Memory, ContextPullBridge.RpgHistoryKey), 2);
                }),
                ("individual history switches register only their boundary", () =>
                {
                    var settings = ResetContext(active: true);
                    settings.enableContextPull = true;
                    settings.pullDiplomacyHistory = false;
                    settings.pullRpgHistory = true;

                    var bridge = new ContextPullBridge();
                    bridge.Register();

                    Assert.True(bridge.IsRegistered);
                    Assert.Equal(
                        "rimchat_rpg_history",
                        Assert.Single(
                            RimMindAPI.Context.ContextKeys.GetAll()).Key);
                }),
                ("unregister removes both public keys symmetrically", () =>
                {
                    var settings = ResetContext(active: true);
                    settings.pullDiplomacyHistory = true;
                    settings.pullRpgHistory = true;
                    var bridge = new ContextPullBridge();
                    bridge.Register();

                    bridge.Unregister();

                    Assert.False(bridge.IsRegistered);
                    Assert.Empty(RimMindAPI.Context.ContextKeys.GetAll());
                    Assert.Equal(0.5f, RimMindAPI.Context.RelevanceTable.GetRelevance(ScenarioIds.Storyteller, ContextPullBridge.RpgHistoryKey), 2);
                }),
                ("RimChatBridgeCoordinator manages gates, incident listener, and context pull symmetrically", () =>
                {
                    var settings = ResetContext(active: false);
                    RimChatBridgeCoordinator.ResetForTesting();
                    RimMindAPI.Ext.Reset();

                    RimChatBridgeCoordinator.Register();
                    Assert.Empty(RimMindAPI.Ext.Get<ISkipCheck>().All);
                    Assert.Empty(RimMindAPI.Ext.Get<IIncidentExecutedListener>().All);
                    Assert.Empty(RimMindAPI.Context.ContextKeys.GetAll());

                    settings = ResetContext(active: true);
                    settings.pullDiplomacyHistory = true;
                    settings.pullRpgHistory = false;
                    RimChatBridgeCoordinator.ResetForTesting();
                    RimMindAPI.Ext.Reset();

                    RimChatBridgeCoordinator.Register();

                    Assert.Equal(
                        new[]
                        {
                            "rimchat_bridge_dialogue",
                            "rimchat_bridge_floatmenu",
                            "rimchat_bridge_action",
                            "rimchat_bridge_storyteller"
                        },
                        RimMindAPI.Ext.Get<ISkipCheck>().All.Select(g => g.Id));
                    Assert.Single(RimMindAPI.Ext.Get<IIncidentExecutedListener>().All);
                    Assert.All(RimChatBridgeCoordinator.Modules, m => Assert.True(m.IsRegistered));
                    Assert.Equal("rimchat_diplomacy", Assert.Single(RimMindAPI.Context.ContextKeys.GetAll()).Key);

                    // RefreshContextPull updates only providers without re-registering skip checks
                    int beforeCount = RimMindAPI.ExtensionRegisterCount;
                    settings.pullDiplomacyHistory = false;
                    settings.pullRpgHistory = true;
                    RimChatBridgeCoordinator.RefreshContextPull();
                    Assert.Equal(beforeCount, RimMindAPI.ExtensionRegisterCount);
                    Assert.Equal("rimchat_rpg_history", Assert.Single(RimMindAPI.Context.ContextKeys.GetAll()).Key);

                    RimChatBridgeCoordinator.Unregister();

                    Assert.Empty(RimMindAPI.Ext.Get<ISkipCheck>().All);
                    Assert.Empty(RimMindAPI.Ext.Get<IIncidentExecutedListener>().All);
                    Assert.All(RimChatBridgeCoordinator.Modules, m => Assert.False(m.IsRegistered));
                    Assert.Empty(RimMindAPI.Context.ContextKeys.GetAll());

                    RimChatBridgeCoordinator.ResetForTesting();
                }),
                ("registered diplomacy provider projects most recent 3 sessions and separates header with newline", () =>
                {
                    BridgeRimChatSettings settings = ResetContext(active: true);
                    settings.pullDiplomacyHistory = true;
                    settings.pullRpgHistory = false;
                    DiplomacyManagerProbe.Instance.SessionsForTest.Clear();
                    DiplomacyManagerProbe.Instance.SessionsForTest.Add(
                        new DiplomacySessionProbe
                        {
                            faction = "OldestFaction",
                            messages = new ArrayList
                            {
                                new DiplomacyMessageProbe { sender = "Old", message = "should be skipped" }
                            }
                        });
                    DiplomacyManagerProbe.Instance.SessionsForTest.Add(
                        new DiplomacySessionProbe
                        {
                            faction = "Outlanders",
                            messages = new ArrayList
                            {
                                new DiplomacyMessageProbe { sender = "old", message = "discarded" },
                                new DiplomacyMessageProbe { sender = "Lia", message = "one" },
                                new DiplomacyMessageProbe { sender = "Lia", message = "two" },
                                new DiplomacyMessageProbe { sender = "Lia", message = new string('x', 130) },
                                new DiplomacyMessageProbe { sender = "player", message = "four", isPlayer = true }
                            }
                        });
                    DiplomacyManagerProbe.Instance.SessionsForTest.Add(
                        new DiplomacySessionProbe
                        {
                            faction = "Empire",
                            messages = new ArrayList
                            {
                                new DiplomacyMessageProbe { sender = "Consul", message = "greetings" }
                            }
                        });
                    DiplomacyManagerProbe.Instance.SessionsForTest.Add(
                        new DiplomacySessionProbe
                        {
                            faction = "Tribe",
                            messages = new ArrayList
                            {
                                new DiplomacyMessageProbe { sender = "Chief", message = "peace" }
                            }
                        });
                    RimChatApiShim.ConfigureTypesForTesting(
                        diplomacyManagerType: typeof(DiplomacyManagerProbe),
                        rpgArchiveManagerType: null);
                    var bridge = new ContextPullBridge();
                    bridge.Register();

                    var meta = Assert.Single(
                        RimMindAPI.Context.ContextKeys.GetAll());
                    var def = Assert.IsType<ContextProviderDef>(meta.Def);
                    string? projected = def.Provider(
                        new ProviderContext("contract", "trace"),
                        CancellationToken.None).GetAwaiter().GetResult();

                    Assert.NotNull(projected);
                    Assert.StartsWith("[RimChat Diplomacy]" + Environment.NewLine + "## Outlanders", projected);
                    Assert.DoesNotContain("OldestFaction", projected);
                    Assert.Contains("## Outlanders", projected);
                    Assert.Contains("## Empire", projected);
                    Assert.Contains("## Tribe", projected);
                    Assert.DoesNotContain("discarded", projected);
                    Assert.Contains("[Player] four", projected);
                    Assert.Contains("...", projected);
                }),
                ("hardened reflection contract supports property-based RPG schema and circuit-breaks on mismatch", () =>
                {
                    BridgeRimChatSettings settings = ResetContext(active: true);
                    settings.pullDiplomacyHistory = false;
                    settings.pullRpgHistory = true;
                    ResetPawnSources();
                    var pawn = new Verse.Pawn { thingIDNumber = 77 };
                    Verse.Find.Maps.Add(MapWith(pawn));

                    RpgArchiveManagerPropertyProbe.Instance.ArchiveCache.Clear();
                    RpgArchiveManagerPropertyProbe.Instance.ArchiveCache[77] = new RpgArchivePropertyProbe
                    {
                        PawnLoadId = 77,
                        Sessions = new ArrayList
                        {
                            new RpgSessionPropertyProbe
                            {
                                Turns = new ArrayList
                                {
                                    new RpgTurnPropertyProbe { IsPlayer = true, SpeakerName = "P", Text = "How are you?" },
                                    new RpgTurnPropertyProbe { IsPlayer = false, SpeakerName = "Alice", Text = "Holding the perimeter." }
                                }
                            }
                        }
                    };
                    RimChatApiShim.ConfigureTypesForTesting(
                        diplomacyManagerType: null,
                        rpgArchiveManagerType: typeof(RpgArchiveManagerPropertyProbe));

                    var bridge = new ContextPullBridge();
                    bridge.Register();
                    var meta = Assert.Single(RimMindAPI.Context.ContextKeys.GetAll());
                    var def = Assert.IsType<ContextProviderDef>(meta.Def);

                    string? text = def.Provider(
                        new ProviderContext(ScenarioIds.Dialogue, "trace") { PawnId = 77 },
                        CancellationToken.None).GetAwaiter().GetResult();

                    Assert.NotNull(text);
                    Assert.Contains("[RimChat RPG History]", text!);
                    Assert.Contains("[Player] How are you?", text);
                    Assert.Contains("[Alice] Holding the perimeter.", text);

                    // Schema mismatch disables RPG pull cleanly without throwing
                    RpgArchiveManagerPropertyProbe.Instance.ArchiveCache[77] = new object();
                    Assert.Null(def.Provider(
                        new ProviderContext(ScenarioIds.Dialogue, "trace") { PawnId = 77 },
                        CancellationToken.None).GetAwaiter().GetResult());
                }));
        }

        [Fact]
        public void Pawn_lookup_preserves_world_and_all_map_boundaries()
        {
            ContractCaseRunner.Run(
                ("active map colonists are resolved without scanning world pawns", () =>
                {
                    ResetPawnSources();
                    var worldPawn = new Verse.Pawn { thingIDNumber = 41 };
                    var mapPawn = new Verse.Pawn { thingIDNumber = 41 };
                    Verse.Find.WorldPawns.AllPawnsAlive.Add(worldPawn);
                    Verse.Find.Maps.Add(MapWith(mapPawn));

                    Assert.Same(mapPawn, ContextPullBridge.TryFindPawnById(41));
                }),
                ("colonists on non-current maps remain visible", () =>
                {
                    ResetPawnSources();
                    var otherMapPawn = new Verse.Pawn { thingIDNumber = 42 };
                    Verse.Find.CurrentMap = MapWith(new Verse.Pawn { thingIDNumber = 1 });
                    Verse.Find.Maps.Add(Verse.Find.CurrentMap);
                    Verse.Find.Maps.Add(MapWith(otherMapPawn));

                    Assert.Same(otherMapPawn, ContextPullBridge.TryFindPawnById(42));
                }),
                ("inactive or prisoner pawns are rejected", () =>
                {
                    ResetPawnSources();
                    var deadPawn = new Verse.Pawn { thingIDNumber = 50, Dead = true };
                    var prisonerPawn = new Verse.Pawn { thingIDNumber = 51, IsPrisoner = true };
                    Verse.Find.Maps.Add(MapWith(deadPawn));
                    Verse.Find.Maps.Add(MapWith(prisonerPawn));

                    Assert.Null(ContextPullBridge.TryFindPawnById(50));
                    Assert.Null(ContextPullBridge.TryFindPawnById(51));
                }),
                ("unknown pawn id has no projected context target", () =>
                {
                    ResetPawnSources();
                    Assert.Null(ContextPullBridge.TryFindPawnById(99));
                }));
        }

        [Fact]
        public void API_shim_preserves_reflection_success_and_failure_contracts()
        {
            ContractCaseRunner.Run(
                ("static property, static field, and manager singletons are exposed", () =>
                {
                    Assert.Equal(
                        "value",
                        RimChatApiShim.GetStaticPropertyValue(
                            typeof(ManagerProbe),
                            "StaticValue"));
                    Assert.Same(
                        ManagerProbe.Instance,
                        RimChatApiShim.TryGetManagerInstance(typeof(ManagerProbe)));
                    Assert.Same(
                        DiplomacyManagerProbe.Instance,
                        RimChatApiShim.TryGetManagerInstance(typeof(DiplomacyManagerProbe)));
                }),
                ("public and private instance fields honor binding flags and cache FieldInfo", () =>
                {
                    var probe = new FieldProbe();

                    Assert.Equal(
                        "public",
                        RimChatApiShim.GetInstanceFieldValue(probe, "PublicValue"));
                    Assert.Equal(
                        "private",
                        RimChatApiShim.GetInstanceFieldValue(
                            probe,
                            "_privateValue",
                            BindingFlags.NonPublic | BindingFlags.Instance));
                    Assert.Same(
                        RimChatApiShim.GetCachedField(typeof(FieldProbe), "PublicValue"),
                        RimChatApiShim.GetCachedField(typeof(FieldProbe), "PublicValue"));
                    Assert.Same(
                        RimChatApiShim.GetCachedMethod(typeof(ManagerProbe), "Ping"),
                        RimChatApiShim.GetCachedMethod(typeof(ManagerProbe), "Ping"));
                }),
                ("missing reflection members fail closed", () =>
                {
                    var probe = new FieldProbe();

                    Assert.Null(RimChatApiShim.GetStaticPropertyValue(
                        typeof(ManagerProbe),
                        "Missing"));
                    Assert.Null(RimChatApiShim.GetInstanceFieldValue(probe, "Missing"));
                    Assert.Null(RimChatApiShim.TryGetManagerInstance(null));
                }));
        }

        private static BridgeRimChatSettings ResetContext(bool active)
        {
            RimChatDetector.UseActiveProbeForTesting(_ => active);
            BridgeRimChatSettings.ResetForTesting();
            RimMind.Presentation.Api.RimMindAPI.ResetCounts();
            RimMind.Presentation.Api.RimMindAPI.Context.ContextKeys.Clear();
            RimMind.Presentation.Api.RimMindAPI.Context.RelevanceTable.Clear();
            return BridgeRimChatSettings.Get();
        }

        private static void ResetPawnSources()
        {
            Verse.Find.WorldPawns = new Verse.WorldPawnsHolder();
            Verse.Find.Maps.Clear();
            Verse.Find.CurrentMap = null;
        }

        private static Verse.MapHolder MapWith(Verse.Pawn pawn)
        {
            return new Verse.MapHolder
            {
                mapPawns = new Verse.MapPawnsHolder
                {
                    FreeColonists = { pawn }
                }
            };
        }

        private sealed class ManagerProbe
        {
            public static string StaticValue => "value";
            public static ManagerProbe Instance { get; } = new ManagerProbe();
            public static string Ping() => "pong";
        }

        private sealed class FieldProbe
        {
            public string PublicValue = "public";
#pragma warning disable CS0414
            private string _privateValue = "private";
#pragma warning restore CS0414
        }

        private sealed class DiplomacyManagerProbe
        {
            public static DiplomacyManagerProbe Instance = new DiplomacyManagerProbe();

            private readonly IList dialogueSessions = new ArrayList();

            internal IList SessionsForTest => dialogueSessions;
        }

        private sealed class DiplomacySessionProbe
        {
            public object faction = string.Empty;
            public IList messages = new ArrayList();
        }

        private sealed class DiplomacyMessageProbe
        {
            public string sender = string.Empty;
            public string message = string.Empty;
            public bool isPlayer;
        }

        private sealed class RpgArchiveManagerPropertyProbe
        {
            public static RpgArchiveManagerPropertyProbe Instance { get; } = new RpgArchiveManagerPropertyProbe();
            public Hashtable ArchiveCache { get; } = new Hashtable();
        }

        private sealed class RpgArchivePropertyProbe
        {
            public int PawnLoadId { get; set; }
            public IList Sessions { get; set; } = new ArrayList();
        }

        private sealed class RpgSessionPropertyProbe
        {
            public IList Turns { get; set; } = new ArrayList();
        }

        private sealed class RpgTurnPropertyProbe
        {
            public bool IsPlayer { get; set; }
            public string SpeakerName { get; set; } = string.Empty;
            public string Text { get; set; } = string.Empty;
        }
    }
}
