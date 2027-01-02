using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 따로 받는 자원을 주소(ContentAddress)로 불러오고 푸는 유일한 창구. Addressables 는 여기와 ContentCatalog 에서만 부른다.
    /// 자원이 앱에 들어 있는지 서버에서 받는지는 빌드(ContentBuildProcessor)와 지금 쓰는 자원 목록(ContentCatalog)이 정하고, 부르는 쪽은 구분하지 않는다. 받은 묶음은 기기에 남아 다음에는 다시 받지 않는다(웹은 브라우저의 캐시에 맡긴다).
    /// 불러오기는 늘 코루틴이다(웹은 기다리지 않고 바로 얻을 수 없다). 실패하면 RetryDelays 간격으로 다시 해 보고, 그래도 안 되면 불러오지 못한 채 끝난다(IsLoaded 로 확인한다).
    /// 무엇을 언제 불러오고 풀지는 GameContent 와 MapLoader 가 정한다.
    /// </summary>
    public sealed class ContentLoader : IDisposable
    {
        private static readonly float[] RetryDelays = { 1f, 3f };

        private readonly Dictionary<string, AsyncOperationHandle> _handles = new Dictionary<string, AsyncOperationHandle>();

        /// <summary>지금 불러오는 중인 것들의 주소. 진행률을 재는 대상이다. 모두 불러온 뒤 새로 시작하면 비우고 다시 모은다.</summary>
        private readonly HashSet<string> _batch = new HashSet<string>();

        /// <summary>_batch 가 내려받을 바이트 수. 실패한 묶음은 그 순간 전체 크기에서 빠지므로 본 것 중 가장 큰 값을 쓴다(줄면 막대가 다 찬 것처럼 튄다).</summary>
        private long _batchBytes;

        private bool _disposed;

        /// <summary>
        /// 지금 불러오는 것들의 진행률(0~1). 내려받는 것이 있으면 받은 바이트 기준이다(개수로 재면 작은 것만 받고도 거의 찬 것처럼 보인다). 없으면 개수 기준.
        /// 실패해 다시 해 보려고 기다리는 것이 있으면 얼마나 받아야 할지 알 수 없어 0. 불러오는 것이 없으면 1.
        /// </summary>
        public float Progress
        {
            get
            {
                if (_batch.Count == 0)
                    return 1f;

                long total = 0;
                long downloaded = 0;
                float opened = 0f;
                foreach (string address in _batch)
                {
                    if (!_handles.TryGetValue(address, out AsyncOperationHandle handle) || !handle.IsValid() || (handle.IsDone && !IsSucceeded(handle)))
                        return 0f;

                    DownloadStatus download = handle.GetDownloadStatus();
                    total += download.TotalBytes;
                    downloaded += download.DownloadedBytes;
                    opened += handle.PercentComplete;
                }

                _batchBytes = Math.Max(_batchBytes, total);
                return _batchBytes > downloaded ? (float)downloaded / _batchBytes : opened / _batch.Count;
            }
        }

        public bool IsLoaded(string address)
        {
            return _handles.TryGetValue(address, out AsyncOperationHandle handle) && IsSucceeded(handle);
        }

        /// <summary>불러온 에셋. 불러오지 않았으면 null.</summary>
        public T Get<T>(string address) where T : Object
        {
            return IsLoaded(address) ? _handles[address].Result as T : null;
        }

        /// <summary>에셋들을 함께 불러온다(이미 불러온 것은 건너뛴다). 끝나면 Get 으로 꺼낸다.</summary>
        public IEnumerator Load<T>(IReadOnlyCollection<string> addresses) where T : Object
        {
            return LoadWithRetry(addresses, address => Addressables.LoadAssetAsync<T>(address));
        }

        /// <summary>씬을 지금 씬 위에 덧붙여(Additive) 불러온다. 끝나면 GetScene 으로 꺼낸다.</summary>
        public IEnumerator LoadScene(string address)
        {
            return LoadWithRetry(new[] { address }, key => Addressables.LoadSceneAsync(key, LoadSceneMode.Additive));
        }

        /// <summary>불러온 씬. 불러오지 않았으면 유효하지 않은 씬.</summary>
        public Scene GetScene(string address)
        {
            return IsLoaded(address) ? ((SceneInstance)_handles[address].Result).Scene : default;
        }

        /// <summary>불러온 씬을 내리고 그 묶음을 푼다.</summary>
        public IEnumerator UnloadScene(string address)
        {
            if (!IsLoaded(address))
                yield break;

            AsyncOperationHandle handle = _handles[address];
            _handles.Remove(address);
            yield return Addressables.UnloadSceneAsync(handle);
        }

        /// <summary>에셋을 푼다. 이 에셋으로 만든 오브젝트를 모두 지운 뒤에 부른다. 불러오는 중이면 그대로 둔다.</summary>
        public void Release(string address)
        {
            if (!IsLoaded(address))
                return;

            Addressables.Release(_handles[address]);
            _handles.Remove(address);
        }

        /// <summary>불러온 에셋을 모두 푼다(경기 씬을 떠날 때). 덧붙인 씬은 경기 씬과 함께 내려가며 Addressables 가 스스로 푼다.</summary>
        public void Dispose()
        {
            _disposed = true;
            foreach (AsyncOperationHandle handle in _handles.Values)
            {
                if (handle.IsValid() && !(handle.IsDone && handle.Result is SceneInstance))
                    Addressables.Release(handle);
            }

            _handles.Clear();
            _batch.Clear();
        }

        private IEnumerator LoadWithRetry(IReadOnlyCollection<string> addresses, Func<string, AsyncOperationHandle> start)
        {
            for (int attempt = 0; ; attempt++)
            {
                foreach (string address in addresses)
                    Begin(address, start);

                foreach (string address in addresses)
                {
                    while (_handles.TryGetValue(address, out AsyncOperationHandle handle) && handle.IsValid() && !handle.IsDone)
                        yield return null;
                }

                if (_disposed)
                    yield break;

                List<string> failed = addresses.Where(address => !IsLoaded(address)).ToList();
                foreach (string address in failed)
                    Discard(address);
                if (failed.Count == 0)
                    yield break;

                if (attempt >= RetryDelays.Length)
                {
                    Debug.LogError($"[ContentLoader] 자원을 불러오지 못함: {string.Join(", ", failed)}");
                    yield break;
                }

                yield return new WaitForSecondsRealtime(RetryDelays[attempt]);
                if (_disposed)
                    yield break;
            }
        }

        private void Begin(string address, Func<string, AsyncOperationHandle> start)
        {
            if (_handles.ContainsKey(address))
                return;

            if (_batch.All(IsLoaded))
            {
                _batch.Clear();
                _batchBytes = 0;
            }

            _handles[address] = start(address);
            _batch.Add(address);
        }

        /// <summary>실패한 요청을 버린다. 남겨 두면 다시 불러올 때 실패한 결과를 그대로 받는다.</summary>
        private void Discard(string address)
        {
            if (!_handles.TryGetValue(address, out AsyncOperationHandle handle))
                return;

            _handles.Remove(address);
            if (handle.IsValid())
                Addressables.Release(handle);
        }

        private static bool IsSucceeded(AsyncOperationHandle handle)
        {
            return handle.IsValid() && handle.IsDone && handle.Status == AsyncOperationStatus.Succeeded;
        }
    }
}
