using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniChess.Protocol;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 지금 쓰는 자원 목록(어느 주소의 자원이 어느 묶음에 있는지). 처음에는 앱에 든 목록이고, 서버가 알린 목록(ContentAssets)이 다르면 그것으로 바꾼다.
    ///   1. Prepare: 새 목록을 받아 해시를 확인하고 기기에 저장한다. 웹이 아니면 앱에도 기기에도 없는 묶음까지 모두 받는다(네트워크 없이도 계속 할 수 있게).
    ///      웹은 묶음을 쓸 때 받는다. 여기까지는 지금 쓰는 자원을 건드리지 않으므로 경기 중에도 된다.
    ///   2. Open: 준비된 목록으로 바꾼다. 불러온 묶음이 없을 때만 바꿀 수 있어 경기 씬이 시작할 때 부른다(앱을 켠 뒤 처음이면 지난번에 준비한 목록을 그대로 쓴다).
    /// 묶음 파일 이름에 해시가 있어, 이름이 같으면 같은 내용이다. 새 목록의 묶음이라도 앱에 같은 이름이 있으면 앱의 것을 읽는다.
    /// 자원을 묶음 없이 읽는 에디터(Use Asset Database)에서는 아무것도 하지 않는다. Addressables 의 목록이 앱 전체에 하나라 이 클래스도 정적이다.
    /// </summary>
    public static class ContentCatalog
    {
        /// <summary>
        /// 자원 호환 번호. 앱은 이 번호로 만든 자원만 받는다. 이미 배포한 앱이 새 자원을 읽을 수 없게 되는 변경을 하면 올린다
        /// (묶음에 드는 컴포넌트와 표시 데이터의 클래스나 필드를 바꿈, 주소 형식을 바꿈, Unity 나 Addressables 버전을 올림).
        /// </summary>
        public const int Compatibility = 1;

        /// <summary>서버에서 받는 묶음의 주소가 목록 파일에 적히는 앞부분. 실제 주소는 실행할 때 정한다(목록 파일이 있던 곳).</summary>
        public const string PublishedRoot = "http://published.invalid";

        private const string SavedKey = "MiniChess.ContentCatalog";

        /// <summary>받는 중에 이 시간(초) 동안 아무것도 오지 않으면 끊고 다시 받는다.</summary>
        private const int StallSeconds = 30;
        private const float UnloadSeconds = 10f;
        private static readonly float[] RetryDelays = { 1f, 3f };

        /// <summary>묶음 파일 이름 → 실제로 읽을 경로나 주소.</summary>
        private static readonly Dictionary<string, string> Paths = new Dictionary<string, string>();

        /// <summary>앱과 함께 배포된 묶음의 파일 이름.</summary>
        private static readonly HashSet<string> InApp = new HashSet<string>();

        /// <summary>앱에 든 목록. 묶음 없이 읽는 에디터면 null.</summary>
        private static ResourceLocationMap _builtIn;
        private static ResourceLocationMap _active;

        /// <summary>다음 Open 에서 쓸 목록과 그것을 알린 서버 정보(앱에 든 것이면 null).</summary>
        private static ResourceLocationMap _ready;
        private static ContentAssets _readyAssets;
        private static bool _initialized;

        /// <summary>이 앱이 받을 자원의 플랫폼 이름(ContentAssets.Platform).</summary>
        public static string Platform => PlatformMappingService.GetPlatformPathSubFolder();

        /// <summary>준비를 마쳤고 아직 바꾸지 않은 목록이 있는지. 경기 씬을 다시 열면 바뀐다.</summary>
        public static bool HasPending => _ready != _active;

        private static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

        /// <summary>자원을 불러오기 전에 부른다. 준비된 목록이 있으면 그것으로 바꾼다. contentUrl: 앱에 묶음을 넣지 않은 빌드가 묶음을 받는 곳(NetworkSettings.ContentUrl).</summary>
        public static IEnumerator Open(string contentUrl)
        {
            if (!_initialized)
            {
                yield return Addressables.InitializeAsync();
                _initialized = true;
                ReadBuiltIn(contentUrl);
                ContentAssets saved = LoadSaved();
                if (_builtIn != null && saved != null)
                    yield return Prepare(saved, IsWeb);
            }

            if (!HasPending)
                yield break;

            // 이전 경기 씬이 풀어 놓은 묶음이 다 내려갈 때까지 기다린다. 같은 묶음의 옛 버전이 남아 있으면 새 버전을 불러올 수 없다.
            float deadline = Time.realtimeSinceStartup + UnloadSeconds;
            while (AssetBundle.GetAllLoadedAssetBundles().Any())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogWarning("[ContentCatalog] 이전 자원이 내려가지 않아 이번에는 자원을 바꾸지 않습니다. 앱을 다시 켜면 바뀝니다.");
                    _ready = _active;
                    yield break;
                }

                yield return null;
            }

            Addressables.RemoveResourceLocator(_active);
            Addressables.AddResourceLocator(_ready);
            _active = _ready;
            DeleteUnused();
            Debug.Log($"[ContentCatalog] 자원을 바꿈: {(_readyAssets == null ? "앱에 든 것" : _readyAssets.CatalogUrl)}");
        }

        /// <summary>서버가 알린 목록(null 이면 앱에 든 것)을 준비한다. 이미 준비됐으면 바로 끝난다. 받지 못하면 로그를 남기고 지금 것을 그대로 쓴다.</summary>
        public static IEnumerator Prepare(ContentAssets wanted)
        {
            return Prepare(wanted, true);
        }

        private static IEnumerator Prepare(ContentAssets wanted, bool canDownload)
        {
            if (_builtIn == null || ContentAssets.AreSame(wanted, _readyAssets))
                yield break;

            if (wanted == null)
            {
                SetReady(_builtIn, null);
                yield break;
            }

            string path = CatalogPath(wanted);
            if (!HasFile(path, wanted.CatalogHash))
            {
                byte[] content = null;
                if (canDownload)
                    yield return Fetch(() => UnityWebRequest.Get(wanted.CatalogUrl), request => content = request.downloadHandler.data);
                if (content == null || ContentAssets.HashOf(content) != wanted.CatalogHash || !TryWrite(path, content))
                {
                    Debug.LogWarning($"[ContentCatalog] 자원 목록을 쓸 수 없어 지금 자원을 계속 씁니다({(content == null ? "받지 못함" : "해시가 다르거나 저장하지 못함")}): {wanted.CatalogUrl}");
                    yield break;
                }
            }

            ResourceLocationMap map = null;
            AsyncOperationHandle<IResourceLocator> handle = Addressables.LoadContentCatalogAsync(path, false);
            // 불러오면 Addressables 가 바로 목록에 더한다. 바꿀 때까지는 쓰이지 않게 뺀다.
            handle.Completed += done =>
            {
                map = done.Result as ResourceLocationMap;
                if (done.Result != null)
                    Addressables.RemoveResourceLocator(done.Result);
            };
            while (!handle.IsDone)
                yield return null;
            Addressables.Release(handle);
            if (map == null)
            {
                Debug.LogWarning($"[ContentCatalog] 자원 목록을 읽을 수 없어 지금 자원을 계속 씁니다: {wanted.CatalogUrl}");
                yield break;
            }

            AddPaths(map, wanted.CatalogUrl.Substring(0, wanted.CatalogUrl.LastIndexOf('/')));
            bool complete = true;
            if (!IsWeb)
                yield return PrepareBundles(map, canDownload, done => complete = done);
            if (complete)
                SetReady(map, wanted);
        }

        /// <summary>앱에도 기기에도 없는 묶음을 모두 받아 기기에 저장한다(메모리에 불러오지 않는다).</summary>
        private static IEnumerator PrepareBundles(ResourceLocationMap map, bool canDownload, Action<bool> done)
        {
            List<IResourceLocation> missing = BundlesOf(map).Where(bundle => !InApp.Contains(NameOf(bundle)) && !IsCached(bundle)).ToList();
            if (missing.Count > 0 && !canDownload)
            {
                done(false);
                yield break;
            }

            foreach (IResourceLocation bundle in missing)
            {
                yield return Fetch(
                    () =>
                    {
                        UnityWebRequest request = UnityWebRequestAssetBundle.GetAssetBundle(Paths[NameOf(bundle)], CacheKeyOf(bundle), OptionsOf(bundle).Crc);
                        ((DownloadHandlerAssetBundle)request.downloadHandler).autoLoadAssetBundle = false;
                        return request;
                    },
                    _ => { });
                if (!IsCached(bundle))
                {
                    Debug.LogWarning($"[ContentCatalog] 묶음을 받지 못해 지금 자원을 계속 씁니다: {Paths[NameOf(bundle)]}");
                    done(false);
                    yield break;
                }
            }

            if (missing.Count > 0)
                Debug.Log($"[ContentCatalog] 바뀐 묶음 {missing.Count}개를 받음({missing.Sum(bundle => OptionsOf(bundle).BundleSize) / (1024f * 1024f):0.0} MB)");
            done(true);
        }

        /// <summary>요청을 보내고 성공하면 received 를 부른다. 실패하거나 한동안 아무것도 오지 않으면 RetryDelays 간격으로 다시 보낸다.</summary>
        private static IEnumerator Fetch(Func<UnityWebRequest> create, Action<UnityWebRequest> received)
        {
            for (int attempt = 0; ; attempt++)
            {
                using (UnityWebRequest request = create())
                {
                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    ulong bytes = 0;
                    float lastReceived = Time.realtimeSinceStartup;
                    while (!operation.isDone)
                    {
                        if (request.downloadedBytes != bytes)
                        {
                            bytes = request.downloadedBytes;
                            lastReceived = Time.realtimeSinceStartup;
                        }
                        else if (Time.realtimeSinceStartup - lastReceived > StallSeconds)
                        {
                            request.Abort();
                        }

                        yield return null;
                    }

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        received(request);
                        yield break;
                    }
                }

                if (attempt >= RetryDelays.Length)
                    yield break;
                yield return new WaitForSecondsRealtime(RetryDelays[attempt]);
            }
        }

        private static void ReadBuiltIn(string contentUrl)
        {
            _builtIn = Addressables.ResourceLocators.OfType<ResourceLocationMap>().FirstOrDefault(map => BundlesOf(map).Any());
            _active = _ready = _builtIn;
            if (_builtIn == null)
                return;

            foreach (IResourceLocation bundle in BundlesOf(_builtIn).Where(bundle => !IsPublished(bundle)))
            {
                InApp.Add(NameOf(bundle));
                Paths[NameOf(bundle)] = bundle.InternalId;
            }

            AddPaths(_builtIn, $"{contentUrl.TrimEnd('/')}/{Platform}");
            Addressables.InternalIdTransformFunc = location =>
                IsBundle(location) && Paths.TryGetValue(NameOf(location), out string path) ? path : location.InternalId;
        }

        /// <summary>목록의 묶음을 root 아래에서 받게 한다. 앱에 같은 것이 있으면 앱의 것을 읽는다.</summary>
        private static void AddPaths(ResourceLocationMap map, string root)
        {
            // 묶음 설정의 기본값은 제한이 없어, 통신이 멈추면 실패하지도 않고 로딩 화면에 갇힌다. 이미 올린 목록에도 걸리도록 실행할 때 정한다.
            foreach (IResourceLocation bundle in BundlesOf(map))
                OptionsOf(bundle).Timeout = StallSeconds;

            foreach (IResourceLocation bundle in BundlesOf(map).Where(bundle => IsPublished(bundle) && !InApp.Contains(NameOf(bundle))))
                Paths[NameOf(bundle)] = root + bundle.InternalId.Substring(PublishedRoot.Length).Replace('\\', '/');
        }

        /// <summary>준비된 목록을 정하고 다음에 앱을 켤 때도 쓰게 기억한다. 묶음이 지금 것이나 앱에 든 것과 모두 같으면 바꿀 것이 없으므로 그것을 쓴다.</summary>
        private static void SetReady(ResourceLocationMap map, ContentAssets assets)
        {
            _ready = HasSameBundles(map, _active) ? _active : HasSameBundles(map, _builtIn) ? _builtIn : map;
            _readyAssets = assets;
            if (_ready == _builtIn)
                PlayerPrefs.DeleteKey(SavedKey);
            else
                PlayerPrefs.SetString(SavedKey, JsonUtility.ToJson(new Saved { Build = Application.buildGUID, Url = assets.CatalogUrl, Hash = assets.CatalogHash }));
            PlayerPrefs.Save();
        }

        /// <summary>지난번에 준비한 목록. 그 뒤로 앱이 새로 설치됐으면 앱에 든 것이 더 새것일 수 있으므로 쓰지 않는다(서버에 다시 확인한다).</summary>
        private static ContentAssets LoadSaved()
        {
            string json = PlayerPrefs.GetString(SavedKey, string.Empty);
            Saved saved = json.Length == 0 ? null : JsonUtility.FromJson<Saved>(json);
            return saved == null || saved.Build != Application.buildGUID
                ? null
                : new ContentAssets { Platform = Platform, Compatibility = Compatibility, CatalogUrl = saved.Url, CatalogHash = saved.Hash };
        }

        /// <summary>바꾼 뒤 쓰지 않는 것을 기기에서 지운다: 다른 목록 파일, 같은 묶음의 다른 버전.</summary>
        private static void DeleteUnused()
        {
#if ENABLE_CACHING
            foreach (IResourceLocation bundle in BundlesOf(_active))
                Caching.ClearOtherCachedVersions(OptionsOf(bundle).BundleName, Hash128.Parse(OptionsOf(bundle).Hash));
#endif

            string used = _readyAssets == null ? null : Path.GetFileName(CatalogPath(_readyAssets));
            try
            {
                if (Directory.Exists(CatalogFolder))
                {
                    foreach (string file in Directory.GetFiles(CatalogFolder).Where(file => Path.GetFileName(file) != used))
                        File.Delete(file);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[ContentCatalog] 옛 자원 목록을 지우지 못함: {exception.Message}");
            }
        }

        private static string CatalogFolder => Path.Combine(Application.persistentDataPath, "ContentCatalog");

        private static string CatalogPath(ContentAssets assets) => Path.Combine(CatalogFolder, assets.CatalogHash + ".json");

        private static bool HasFile(string path, string hash)
        {
            try
            {
                return File.Exists(path) && ContentAssets.HashOf(File.ReadAllBytes(path)) == hash;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static bool TryWrite(string path, byte[] content)
        {
            try
            {
                Directory.CreateDirectory(CatalogFolder);
                File.WriteAllBytes(path, content);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static bool HasSameBundles(ResourceLocationMap a, ResourceLocationMap b)
        {
            return a == b || new HashSet<string>(BundlesOf(a).Select(NameOf)).SetEquals(BundlesOf(b).Select(NameOf));
        }

        /// <summary>기기에 저장돼 있는지. 웹은 Unity 가 저장하지 않고 브라우저의 캐시를 쓰므로 알 수 없다(ENABLE_CACHING 이 없다).</summary>
        private static bool IsCached(IResourceLocation bundle)
        {
#if ENABLE_CACHING
            return Caching.IsVersionCached(CacheKeyOf(bundle));
#else
            return false;
#endif
        }

        private static IEnumerable<IResourceLocation> BundlesOf(ResourceLocationMap map) => map.Locations.Values.SelectMany(locations => locations).Where(IsBundle).Distinct();

        private static bool IsBundle(IResourceLocation location) => location.ResourceType == typeof(IAssetBundleResource);

        private static bool IsPublished(IResourceLocation bundle) => bundle.InternalId.StartsWith(PublishedRoot, StringComparison.Ordinal);

        private static string NameOf(IResourceLocation bundle) => bundle.InternalId.Substring(bundle.InternalId.LastIndexOfAny(new[] { '/', '\\' }) + 1);

        private static AssetBundleRequestOptions OptionsOf(IResourceLocation bundle) => (AssetBundleRequestOptions)bundle.Data;

        private static CachedAssetBundle CacheKeyOf(IResourceLocation bundle) => new CachedAssetBundle(OptionsOf(bundle).BundleName, Hash128.Parse(OptionsOf(bundle).Hash));

        /// <summary>기억해 둔 목록(PlayerPrefs 의 JSON).</summary>
        [Serializable]
        private sealed class Saved
        {
            public string Build;
            public string Url;
            public string Hash;
        }
    }
}
