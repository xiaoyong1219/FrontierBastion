using System;
using System.Collections.Generic;
using FrontierBastion.Core;
using NUnit.Framework;

namespace FrontierBastion.Tests.Editor
{
    public class EventBusTests
    {
        private readonly struct SampleEvent : IGameEvent
        {
            public readonly int Value;

            public SampleEvent(int value)
            {
                Value = value;
            }
        }

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            EventBus.LogSubscriberExceptions = true;
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
            EventBus.LogSubscriberExceptions = true;
        }

        [Test]
        public void SubscribeAndPublish_DeliversStronglyTypedEvent()
        {
            int received = -1;
            using EventSubscription sub = EventBus.Subscribe<SampleEvent>(evt => received = evt.Value);

            Assert.AreEqual(1, EventBus.GetSubscriberCount<SampleEvent>());

            EventBus.Publish(new SampleEvent(42));
            Assert.AreEqual(42, received);
        }

        [Test]
        public void UnsubscribeAndDispose_StopsDelivery()
        {
            int count = 0;
            Action<SampleEvent> handler = _ => count++;

            EventBus.Subscribe(handler);
            EventBus.Publish(new SampleEvent(1));
            Assert.AreEqual(1, count);

            EventBus.Unsubscribe(handler);
            EventBus.Publish(new SampleEvent(2));
            Assert.AreEqual(1, count);
            Assert.AreEqual(0, EventBus.GetSubscriberCount<SampleEvent>());
        }

        [Test]
        public void DuplicateSubscribe_IgnoredSafely()
        {
            int count = 0;
            Action<SampleEvent> handler = _ => count++;

            EventBus.Subscribe(handler);
            EventBus.Subscribe(handler);

            Assert.AreEqual(1, EventBus.GetSubscriberCount<SampleEvent>());
            EventBus.Publish(new SampleEvent(1));
            Assert.AreEqual(1, count);
        }

        [Test]
        public void UnsubscribeDuringPublish_DoesNotThrowAndMaintainsSafety()
        {
            List<int> order = new List<int>();
            Action<SampleEvent> selfRemoving = null;
            selfRemoving = evt =>
            {
                order.Add(evt.Value);
                EventBus.Unsubscribe(selfRemoving);
            };

            EventBus.Subscribe(selfRemoving);
            EventBus.Subscribe<SampleEvent>(evt => order.Add(evt.Value * 10));

            Assert.DoesNotThrow(() => EventBus.Publish(new SampleEvent(3)));
            CollectionAssert.AreEqual(new[] { 3, 30 }, order);

            order.Clear();
            EventBus.Publish(new SampleEvent(4));
            CollectionAssert.AreEqual(new[] { 40 }, order);
        }

        [Test]
        public void ExceptionInOneSubscriber_DoesNotBlockOtherSubscribers()
        {
            EventBus.LogSubscriberExceptions = false;
            bool secondCalled = false;

            EventBus.Subscribe<SampleEvent>(_ => throw new InvalidOperationException("Simulated listener error"));
            EventBus.Subscribe<SampleEvent>(_ => secondCalled = true);

            Assert.DoesNotThrow(() => EventBus.Publish(new SampleEvent(9)));
            Assert.IsTrue(secondCalled);
        }
    }
}
