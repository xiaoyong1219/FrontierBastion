using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrontierBastion.Core
{
    /// <summary>
    /// 订阅句柄，支持使用 using 或 Dispose() 便捷退订事件。
    /// </summary>
    public readonly struct EventSubscription : IDisposable
    {
        private readonly Action _unsubscribeAction;

        internal EventSubscription(Action unsubscribeAction)
        {
            _unsubscribeAction = unsubscribeAction;
        }

        public void Dispose()
        {
            _unsubscribeAction?.Invoke();
        }
    }

    /// <summary>
    /// 全局轻量强类型事件总线。
    /// 采用泛型静态通道（Channel&lt;T&gt;）实现 O(1) 零装箱分发，严禁各业务模块间通过单例直接强耦合。
    /// </summary>
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class EventBus
    {
        private static readonly List<Action> ChannelClearCallbacks = new List<Action>();
        private static readonly object RegistryLock = new object();

        /// <summary>
        /// 当异常发生时是否交由 Unity Debug.LogException 输出（单元测试中可按需切换）。
        /// </summary>
        public static bool LogSubscriberExceptions { get; set; } = true;

        /// <summary>
        /// 兼容 Unity 6 Enter Play Mode (Disabled Domain Reload)，每次进入运行模式前自动清空残留订阅。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            ClearAll();
        }

        /// <summary>
        /// 订阅强类型事件。重复订阅同一回调会被安全忽略。
        /// </summary>
        public static EventSubscription Subscribe<T>(Action<T> handler) where T : struct, IGameEvent
        {
            if (handler == null)
            {
                return default;
            }

            Channel<T>.Subscribe(handler);
            return new EventSubscription(() => Channel<T>.Unsubscribe(handler));
        }

        /// <summary>
        /// 退订强类型事件。
        /// </summary>
        public static void Unsubscribe<T>(Action<T> handler) where T : struct, IGameEvent
        {
            if (handler == null)
            {
                return;
            }

            Channel<T>.Unsubscribe(handler);
        }

        /// <summary>
        /// 发布强类型事件（通过 readonly in 引用传递，避免大结构体拷贝）。
        /// 发布期间允许回调内部安全订阅或退订，且单个订阅者异常不会阻断后续订阅者执行。
        /// </summary>
        public static void Publish<T>(in T gameEvent) where T : struct, IGameEvent
        {
            Channel<T>.Publish(in gameEvent);
        }

        /// <summary>
        /// 获取指定事件类型的当前订阅者数量（用于诊断与单元测试）。
        /// </summary>
        public static int GetSubscriberCount<T>() where T : struct, IGameEvent
        {
            return Channel<T>.Count;
        }

        /// <summary>
        /// 清空指定事件类型的全部订阅者。
        /// </summary>
        public static void Clear<T>() where T : struct, IGameEvent
        {
            Channel<T>.Clear();
        }

        /// <summary>
        /// 清空全局所有已注册通道的订阅者（场景切换/单元测试重置专用）。
        /// </summary>
        public static void ClearAll()
        {
            Action[] callbacks;
            lock (RegistryLock)
            {
                callbacks = ChannelClearCallbacks.ToArray();
            }

            for (int i = 0; i < callbacks.Length; i++)
            {
                callbacks[i]?.Invoke();
            }
        }

        private static void RegisterClearCallback(Action clearCallback)
        {
            lock (RegistryLock)
            {
                ChannelClearCallbacks.Add(clearCallback);
            }
        }

#if UNITY_6000_5_OR_NEWER
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        private static class Channel<T> where T : struct, IGameEvent
        {
            private static readonly List<Action<T>> Subscribers = new List<Action<T>>(8);
            private static Action<T>[] _invocationSnapshot = Array.Empty<Action<T>>();
            private static bool _isDirty = true;
            private static bool _isRegistered;

            public static int Count => Subscribers.Count;

            public static void Subscribe(Action<T> handler)
            {
                if (!_isRegistered)
                {
                    _isRegistered = true;
                    RegisterClearCallback(Clear);
                }

                if (Subscribers.Contains(handler))
                {
                    return;
                }

                Subscribers.Add(handler);
                _isDirty = true;
            }

            public static void Unsubscribe(Action<T> handler)
            {
                if (Subscribers.Remove(handler))
                {
                    _isDirty = true;
                }
            }

            public static void Publish(in T gameEvent)
            {
                if (Subscribers.Count == 0)
                {
                    return;
                }

                if (_isDirty)
                {
                    _invocationSnapshot = Subscribers.ToArray();
                    _isDirty = false;
                }

                // 持有局部快照引用，确保回调内发生重入发布或增删订阅时迭代绝对安全
                Action<T>[] snapshot = _invocationSnapshot;
                for (int i = 0; i < snapshot.Length; i++)
                {
                    try
                    {
                        snapshot[i]?.Invoke(gameEvent);
                    }
                    catch (Exception ex)
                    {
                        if (LogSubscriberExceptions)
                        {
                            Debug.LogException(ex);
                        }
                    }
                }
            }

            public static void Clear()
            {
                Subscribers.Clear();
                _invocationSnapshot = Array.Empty<Action<T>>();
                _isDirty = true;
            }
        }
    }
}
