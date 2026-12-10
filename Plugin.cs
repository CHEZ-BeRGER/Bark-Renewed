using BepInEx;
using System;
using UnityEngine;
using Bark.GUI;
using Bark.Tools;
using Bark.Extensions;
using BepInEx.Configuration;
using System.IO;
using Bark.Modules;
using System.Reflection;
using Bark.Gestures;
using Bark.Networking;
using GorillaLocomotion;
using UnityEngine.UI;
using HarmonyLib;
using System.Collections;
using GorillaNetworking;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

namespace Bark
{
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]

    public class Plugin : BaseUnityPlugin, IInRoomCallbacks
    {
        public static Plugin Instance;
        public static bool initialized, inRoom;
        bool pluginEnabled = false;
        public static AssetBundle assetBundle;
        public static MenuController menuController;
        public static GameObject monkeMenuPrefab;
        public static ConfigFile configFile;
        public static bool IsSteam { get; protected set; }
        public static bool DebugMode { get; protected set; } = false;
        GestureTracker gt;
        NetworkPropertyHandler nph;


        public void Setup()
        {
            if (menuController || !pluginEnabled || !inRoom) return;
            Logging.Debug("Menu:", menuController, "Plugin Enabled:", pluginEnabled, "InRoom:", inRoom);
            try
            {
                if (monkeMenuPrefab == null)
                {
                    Logging.Debug("Bark menu prefab has not loaded");
                    return;
                }
                gt = this.gameObject.GetOrAddComponent<GestureTracker>();
                nph = this.gameObject.GetOrAddComponent<NetworkPropertyHandler>();  
                menuController = Instantiate(monkeMenuPrefab).AddComponent<MenuController>();
            }
            catch (Exception e)
            {
                Logging.Exception(e);
            }
        }

        public void Cleanup()
        {
            try
            {
                Logging.Debug("Cleaning up");
                menuController?.gameObject?.Obliterate();
                gt?.Obliterate();
                nph?.Obliterate();
            }
            catch (Exception e)
            {
                Logging.Exception(e);
            }
            finally
            {
                menuController = null;
                gt = null;
                nph = null;
            }
        }

        void Awake()
        {
            try
            {
                Instance = this;
                Logging.Init();
                CI.Init();
                configFile = new ConfigFile(Path.Combine(Paths.ConfigPath, "Bark.cfg"), true);
                MenuController.BindConfigEntries();
                Logging.Debug("Found", BarkModule.GetBarkModuleTypes().Count, "modules");
                foreach (Type moduleType in BarkModule.GetBarkModuleTypes())
                {
                    MethodInfo bindConfigs = moduleType.GetMethod("BindConfigEntries");
                    if (bindConfigs is null) continue;
                    bindConfigs.Invoke(null, null);
                }
            }
            catch (Exception e) { Logging.Exception(e); }
        }

        void Start()
        {
            try
            {
                Logging.Debug("Start");
                assetBundle = AssetUtils.LoadAssetBundle("Bark/Resources/barkbundle");
                if (assetBundle != null)
                    monkeMenuPrefab = assetBundle.LoadAsset<GameObject>("Bark Menu");
                OnGameInitialized();
                StartCoroutine(InitializeWhenReady());
            }
            catch (Exception e)
            {
                Logging.Exception(e);
            }
        }

        IEnumerator InitializeWhenReady()
        {
            yield return null;

            if (PhotonNetwork.InRoom)
            {
                inRoom = true;
                if (pluginEnabled)
                    Setup();
            }
        }

        public static Text debugText;
        void CreateDebugGUI()
        {
            try
            {
                if (Player.Instance)
                {
                    var canvas = Player.Instance.headCollider.transform.GetComponentInChildren<Canvas>();
                    if (!canvas)
                    {
                        canvas = new GameObject("~~~Bark Debug Canvas").AddComponent<Canvas>();
                        canvas.renderMode = RenderMode.WorldSpace;
                        canvas.transform.SetParent(Player.Instance.headCollider.transform);
                        canvas.transform.localPosition = Vector3.forward * .35f;
                        canvas.transform.localRotation = Quaternion.identity;
                        canvas.transform.localScale = Vector3.one;
                        canvas.gameObject.AddComponent<CanvasScaler>();
                        canvas.gameObject.AddComponent<GraphicRaycaster>();
                        canvas.GetComponent<RectTransform>().localScale = Vector3.one * .035f;
                        var text = new GameObject("~~~Text").AddComponent<Text>();
                        text.transform.SetParent(canvas.transform);
                        text.transform.localPosition = Vector3.zero;
                        text.transform.localRotation = Quaternion.identity;
                        text.transform.localScale = Vector3.one;
                        text.color = Color.green;
                        //text.text = "Hello World";
                        text.fontSize = 24;
                        text.font = Font.CreateDynamicFontFromOSFont("Arial", 24);
                        text.alignment = TextAnchor.MiddleCenter;
                        text.horizontalOverflow = HorizontalWrapMode.Overflow;
                        text.verticalOverflow = VerticalWrapMode.Overflow;
                        text.color = Color.white;
                        text.GetComponent<RectTransform>().localScale = Vector3.one * .02f;
                        debugText = text;
                    }
                }
            }
            catch (Exception e)
            {
                Logging.Exception(e);
            }
        }

        void OnEnable()
        {
            try
            {
                Logging.Debug("OnEnable");
                this.pluginEnabled = true;
                HarmonyPatches.ApplyHarmonyPatches();
                PhotonNetwork.AddCallbackTarget(this);
                if (PhotonNetwork.InRoom)
                {
                    inRoom = true;
                    Setup();
                }
            }
            catch (Exception e)
            {
                Logging.Exception(e);
            }
        }

        void OnDisable()
        {
            try
            {
                Logging.Debug("OnDisable");
                this.pluginEnabled = false;
                HarmonyPatches.RemoveHarmonyPatches();
                PhotonNetwork.RemoveCallbackTarget(this);
                Cleanup();
            }
            catch (Exception e)
            {
                Logging.Exception(e);
            }
        }

        void OnDestroy()
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            Cleanup();
        }

        void OnGameInitialized()
        {
            try
            {
                Logging.Debug("OnGameInitialized");
                initialized = true;
                string platform = string.Empty;
                if (GorillaNetworking.PlayFabAuthenticator.instance != null)
                {
                    Traverse platformField = Traverse.Create(GorillaNetworking.PlayFabAuthenticator.instance).Field("platform");
                    object platformValue = platformField.FieldExists() ? platformField.GetValue() : null;
                    platform = platformValue?.ToString() ?? string.Empty;
                }
                IsSteam = platform.ToLower().Contains("steam");
                if (string.IsNullOrEmpty(platform))
                    IsSteam = Application.platform == RuntimePlatform.WindowsPlayer ||
                        Application.platform == RuntimePlatform.LinuxPlayer;
                Logging.Info("Platform: ", platform, "IsSteam: ", IsSteam);
                if (DebugMode)
                    CreateDebugGUI();
            }
            catch (Exception ex)
            {
                Logging.Exception(ex);
            }
        }

        public void OnJoinedRoom()
        {
            Logging.Debug("Joined room");
            inRoom = true;
            Setup();
        }

        public void OnLeftRoom()
        {
            Logging.Debug("Left room");
            inRoom = false;
            Cleanup();
        }

        public void OnPlayerEnteredRoom(Player newPlayer) { }

        public void OnPlayerLeftRoom(Player otherPlayer) { }

        public void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged) { }

        public void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps) { }

        public void JoinLobby(string name, string gamemode)
        {
            StartCoroutine(JoinLobbyInternal(name, gamemode));
        }

        IEnumerator JoinLobbyInternal(string name, string gamemode)
        {
            PhotonNetworkController.Instance.AttemptDisconnect();
            float disconnectTimeout = Time.time + 10f;
            while (PhotonNetwork.InRoom && Time.time < disconnectTimeout)
            {
                yield return new WaitForSeconds(1f);
                Logging.Debug("Waiting to disconnect");
            }

            if (PhotonNetwork.InRoom)
            {
                Logging.Info("Timed out waiting to disconnect");
                yield break;
            }
            
            string gamemodeCache = GorillaComputer.instance.currentGameMode;
            Logging.Debug("Changing gamemode from", gamemodeCache, "to", gamemode);
            GorillaComputer.instance.currentGameMode = gamemode;
            PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(name);

            float joinTimeout = Time.time + 20f;
            while (!PhotonNetwork.InRoom && Time.time < joinTimeout)
            {
                yield return new WaitForSeconds(1f);
                Logging.Debug("Waiting to connect");
            }

            GorillaComputer.instance.currentGameMode = gamemodeCache;
        }
    }
}
