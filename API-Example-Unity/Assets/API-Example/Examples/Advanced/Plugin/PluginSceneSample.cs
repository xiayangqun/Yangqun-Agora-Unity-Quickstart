#define USE_PLUGIN

using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using Agora.Rtc;
 
 
using System.Runtime.InteropServices;
using AOT;
using io.agora.rtc.demo;


namespace Agora_RTC_Plugin.API_Example.Examples.Advanced.PluginSceneSample
{
    using PluginSamplePtr = IntPtr;
    using RtcEnginePtr = IntPtr;
    
    public class PluginSceneSample : MonoBehaviour
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct AudioCEventParam
        {
            IntPtr buffer;
            int length;
            int samplesChannel;
            int channels;
            int samplesPerSec;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        internal delegate void Audio_Func_Event_Native(IntPtr param);
        internal struct AudioCEventHandler
        {
            internal Audio_Func_Event_Native OnEvent;
        }
        
        [StructLayout(LayoutKind.Sequential)]
        internal struct AudioCEventHandlerNative
        {
            internal IntPtr onEvent;
        }
        internal struct AudioEventHandlerHandle
        {
            internal AudioCEventHandler cEvent;
            internal IntPtr marshal;
            internal IntPtr handle;
        }
        internal static void AllocAudioEventHandlerHandle(ref AudioEventHandlerHandle eventHandlerHandle, Audio_Func_Event_Native onEvent)
        {
            eventHandlerHandle.cEvent = new AudioCEventHandler
            {
                OnEvent = onEvent,
            };

            var cEventHandlerNativeLocal = new AudioCEventHandlerNative
            {
                onEvent = Marshal.GetFunctionPointerForDelegate(eventHandlerHandle.cEvent.OnEvent),
            };

            eventHandlerHandle.marshal = Marshal.AllocHGlobal(Marshal.SizeOf(cEventHandlerNativeLocal));
            Marshal.StructureToPtr(cEventHandlerNativeLocal, eventHandlerHandle.marshal, true);
            eventHandlerHandle.handle = PluginSceneSample.CreateAudioEventHandler(eventHandlerHandle.marshal);
        }
        
        internal static void FreeAudioEventHandlerHandle(ref AudioEventHandlerHandle eventHandlerHandle)
        {
            PluginSceneSample.DestroyAudioEventHandler(eventHandlerHandle.handle);
            eventHandlerHandle.handle = IntPtr.Zero;

            Marshal.FreeHGlobal(eventHandlerHandle.marshal);
            eventHandlerHandle.marshal = IntPtr.Zero;

            eventHandlerHandle.cEvent = new AudioCEventHandler();
        }
        
        #region DllImport

#if USE_PLUGIN

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const string PluginLibName = "AgoraRawDataPlugin";
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        private const string PluginLibName = "AgoraRawDataPluginUnity";
#elif UNITY_IPHONE
		private const string PluginLibName = "__Internal";
#else
        private const string PluginLibName = "AgoraRawDataPlugin";
#endif

        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern PluginSamplePtr CreateSampleAudioPlugin(RtcEnginePtr engine);

        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void DestroySamplePlugin(PluginSamplePtr engine);

        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi,
            CallingConvention = CallingConvention.Cdecl)]
        internal static extern void PutAudioFrameData(PluginSamplePtr plugin, IntPtr buffer, int length);

        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern bool EnablePlugin(PluginSamplePtr engine);

        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern bool DisablePlugin(PluginSamplePtr engine);
        
        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr CreateAudioEventHandler(IntPtr engine);
        
        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void DestroyAudioEventHandler(IntPtr engine);
        
        [System.Runtime.InteropServices.DllImport(PluginLibName, CharSet = System.Runtime.InteropServices.CharSet.Ansi, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void PutOnPlaybackAudioFrameCallback(PluginSamplePtr engine, IntPtr callback);
#endif
        #endregion


        [FormerlySerializedAs("appIdInput")]
        [SerializeField]
        private AppIdInput _appIdInput;

        [Header("_____________Basic Configuration_____________")]
        [FormerlySerializedAs("APP_ID")]
        [SerializeField]
        private string _appID = "";

        [FormerlySerializedAs("TOKEN")]
        [SerializeField]
        private string _token = "";

        [FormerlySerializedAs("CHANNEL_NAME")]
        [SerializeField]
        private string _channelName = "";

        public Text LogText;
        internal Logger Log;
        internal IRtcEngine RtcEngine = null;
        
        AudioSource _audioSource = null;
        
        private AudioEventHandlerHandle handler = new AudioEventHandlerHandle();

#if USE_PLUGIN
        PluginSamplePtr pluginSamplePtr = IntPtr.Zero;
#endif

        // Use this for initialization
        void Start()
        {
            LoadAssetData();
            if (CheckAppId())
            {
                InitEngine();
                JoinChannel();
            }
        }

        // Update is called once per frame
        void Update()
        {
            PermissionHelper.RequestMicrophontPermission();
            PermissionHelper.RequestCameraPermission();
        }

        //Show data in AgoraBasicProfile
        [ContextMenu("ShowAgoraBasicProfileData")]
        private void LoadAssetData()
        {
            if (_appIdInput == null) return;
            _appID = _appIdInput.appID;
            _token = _appIdInput.token;
            _channelName = _appIdInput.channelName;
        }

        private bool CheckAppId()
        {
            Log = new Logger(LogText);
            return Log.DebugAssert(_appID.Length > 10, "Please fill in your appId in API-Example/profile/appIdInput.asset");
        }

        private void InitEngine()
        {
            RtcEngine = Agora.Rtc.RtcEngine.CreateAgoraRtcEngine();
            UserEventHandler handler = new UserEventHandler(this);
            RtcEngineContext context = new RtcEngineContext();
            context.appId = _appID;
            context.channelProfile = CHANNEL_PROFILE_TYPE.CHANNEL_PROFILE_LIVE_BROADCASTING;
            context.audioScenario = AUDIO_SCENARIO_TYPE.AUDIO_SCENARIO_DEFAULT;
            context.areaCode = AREA_CODE.AREA_CODE_GLOB;
            RtcEngine.Initialize(context);
            RtcEngine.InitEventHandler(handler);
            
            //初始化rtcEngine后开启插件，激活C++代码。
#if USE_PLUGIN
            if (this.pluginSamplePtr == IntPtr.Zero)
            {
                RtcEnginePtr rtcEnginePtr = IntPtr.Zero;
                this.RtcEngine.GetNativeHandler(ref rtcEnginePtr);
                this.pluginSamplePtr = CreateSampleAudioPlugin(rtcEnginePtr);

                bool result = EnablePlugin(this.pluginSamplePtr);
                this.Log.UpdateLog("Enable Plugin :" + result);
                
                //注册回调函onEvent到C++里
                AllocAudioEventHandlerHandle(ref this.handler, OnEvent);
                PutOnPlaybackAudioFrameCallback(this.pluginSamplePtr, this.handler.handle);
            }
#endif
        }

        private void OnAudioRead(float[] data)
        {
            //当AudioSource音频数据来了,将数据送入到C++里
            if (this.pluginSamplePtr != IntPtr.Zero)
            {
                GCHandle dataHandle = GCHandle.Alloc(data, GCHandleType.Pinned);
                IntPtr buffer = Marshal.UnsafeAddrOfPinnedArrayElement(data, 0);
                PutAudioFrameData(this.pluginSamplePtr, buffer, data.Length);
                dataHandle.Free();
            }
        }

        [MonoPInvokeCallback(typeof(Audio_Func_Event_Native))]
        internal static void OnEvent(IntPtr param)
        {
            AudioCEventParam eventParam = (AudioCEventParam)Marshal.PtrToStructure(param, typeof(AudioCEventParam));
            //从C++的 onPlaybackAudioFrame 函数跑上来的回调，注意这个函数的运行在unity子线程中触发   
        }


        public void JoinChannel()
        {
            RtcEngine.SetClientRole(CLIENT_ROLE_TYPE.CLIENT_ROLE_BROADCASTER);
            RtcEngine.EnableAudio();
            RtcEngine.EnableVideo();
            RtcEngine.JoinChannel(_token, _channelName, "", 0);
        }


        private void OnDestroy()
        {
            if (RtcEngine == null) return;
            
            //销毁rtcEngine之前记得关闭插件
            if (this.pluginSamplePtr != IntPtr.Zero)
            {
                //回收注册到C++里的指针
                PutOnPlaybackAudioFrameCallback(this.pluginSamplePtr, IntPtr.Zero);
                FreeAudioEventHandlerHandle(ref this.handler);
                
                bool result = DisablePlugin(this.pluginSamplePtr);
                this.Log.UpdateLog("Disable Plugin :" + result);
                DestroySamplePlugin(this.pluginSamplePtr);
                this.pluginSamplePtr = IntPtr.Zero;
            }
            RtcEngine.InitEventHandler(null);
            RtcEngine.LeaveChannel();
            RtcEngine.Dispose();
        }

        internal string GetChannelName()
        {
            return _channelName;
        }



        internal static void MakeVideoView(uint uid, string channelId = "")
        {
            var go = GameObject.Find(uid.ToString());
            if (!ReferenceEquals(go, null))
            {
                return; // reuse
            }

            // create a GameObject and assign to this new user
            var videoSurface = MakeImageSurface(uid.ToString());
            if (ReferenceEquals(videoSurface, null)) return;
            // configure videoSurface
            if (uid == 0)
            {
                videoSurface.SetForUser(uid, channelId);
            }
            else
            {
                videoSurface.SetForUser(uid, channelId, VIDEO_SOURCE_TYPE.VIDEO_SOURCE_REMOTE);
            }

            videoSurface.OnTextureSizeModify += (int width, int height) =>
            {
                var transform = videoSurface.GetComponent<RectTransform>();
                if (transform)
                {
                    //If render in RawImage. just set rawImage size.
                    transform.sizeDelta = new Vector2(width / 2, height / 2);
                    transform.localScale = Vector3.one;
                }
                else
                {
                    //If render in MeshRenderer, just set localSize with MeshRenderer
                    float scale = (float)height / (float)width;
                    videoSurface.transform.localScale = new Vector3(-1, 1, scale);
                }
                Debug.Log("OnTextureSizeModify: " + width + "  " + height);
            };

            videoSurface.SetEnable(true);
        }

        // VIDEO TYPE 1: 3D Object
        private static VideoSurface MakePlaneSurface(string goName)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);

            if (go == null)
            {
                return null;
            }

            go.name = goName;
            var mesh = go.GetComponent<MeshRenderer>();
            if (mesh != null)
            {
                Debug.LogWarning("VideoSureface update shader");
                mesh.material = new Material(Shader.Find("Unlit/Texture"));
            }
            // set up transform
            go.transform.Rotate(-90.0f, 0.0f, 0.0f);
            go.transform.position = Vector3.zero;
            go.transform.localScale = new Vector3(0.25f, 0.5f, 0.5f);

            // configure videoSurface
            var videoSurface = go.AddComponent<VideoSurface>();
            return videoSurface;
        }

        // Video TYPE 2: RawImage
        private static VideoSurface MakeImageSurface(string goName)
        {
            GameObject go = new GameObject();

            if (go == null)
            {
                return null;
            }

            go.name = goName;
            // to be renderered onto
            go.AddComponent<RawImage>();
            // make the object draggable
            go.AddComponent<UIElementDrag>();
            var canvas = GameObject.Find("VideoCanvas");
            if (canvas != null)
            {
                go.transform.parent = canvas.transform;
                Debug.Log("add video view");
            }
            else
            {
                Debug.Log("Canvas is null video view");
            }

            // set up transform
            go.transform.Rotate(0f, 0.0f, 180.0f);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(2f, 3f, 1f);

            // configure videoSurface
            var videoSurface = go.AddComponent<VideoSurface>();
            return videoSurface;
        }

        internal static void DestroyVideoView(uint uid)
        {
            var go = GameObject.Find(uid.ToString());
            if (!ReferenceEquals(go, null))
            {
                Destroy(go);
            }
        }

 

        public void onDisablePluginButtonClick()
        {
#if USE_PLUGIN
          
#else
            this.Log.UpdateLog("if you want use plugin, you need uncomment the first line in PluginSceneSample.cs and import VideoObserverPlugin into this project");
#endif
        }
    }


    internal class UserEventHandler : IRtcEngineEventHandler
    {
        private readonly PluginSceneSample _sample;

        internal UserEventHandler(PluginSceneSample videoSample)
        {
            _sample = videoSample;
        }

        public override void OnError(int err, string msg)
        {
            _sample.Log.UpdateLog(string.Format("OnError err: {0}, msg: {1}", err, msg));
        }

        public override void OnJoinChannelSuccess(RtcConnection connection, int elapsed)
        {
            int build = 0;
            Debug.Log("Agora: OnJoinChannelSuccess ");
            _sample.Log.UpdateLog(string.Format("sdk version: ${0}",
                _sample.RtcEngine.GetVersion(ref build)));
            _sample.Log.UpdateLog(string.Format("sdk build: ${0}",
              build));
            _sample.Log.UpdateLog(
                string.Format("OnJoinChannelSuccess channelName: {0}, uid: {1}, elapsed: {2}",
                                connection.channelId, connection.localUid, elapsed));

            PluginSceneSample.MakeVideoView(0);
        }

        public override void OnRejoinChannelSuccess(RtcConnection connection, int elapsed)
        {
            _sample.Log.UpdateLog("OnRejoinChannelSuccess");
        }

        public override void OnLeaveChannel(RtcConnection connection, RtcStats stats)
        {
            _sample.Log.UpdateLog("OnLeaveChannel");
            PluginSceneSample.DestroyVideoView(0);
        }

        public override void OnClientRoleChanged(RtcConnection connection, CLIENT_ROLE_TYPE oldRole, CLIENT_ROLE_TYPE newRole, ClientRoleOptions newRoleOptions)
        {
            _sample.Log.UpdateLog("OnClientRoleChanged");
        }

        public override void OnUserJoined(RtcConnection connection, uint uid, int elapsed)
        {
            _sample.Log.UpdateLog(string.Format("OnUserJoined uid: ${0} elapsed: ${1}", uid, elapsed));
            PluginSceneSample.MakeVideoView(uid, _sample.GetChannelName());
        }

        public override void OnUserOffline(RtcConnection connection, uint uid, USER_OFFLINE_REASON_TYPE reason)
        {
            _sample.Log.UpdateLog(string.Format("OnUserOffLine uid: ${0}, reason: ${1}", uid,
                (int)reason));
            PluginSceneSample.DestroyVideoView(uid);
        }

        public override void OnUplinkNetworkInfoUpdated(UplinkNetworkInfo info)
        {
            _sample.Log.UpdateLog("OnUplinkNetworkInfoUpdated");
        }
    }

}
