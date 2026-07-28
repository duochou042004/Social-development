self.addEventListener('push', (event) => {
  let payload = {};
  try {
    payload = event.data ? event.data.json() : {};
  } catch {
    payload = { body: event.data ? event.data.text() : '' };
  }

  const title = typeof payload.title === 'string'
    ? payload.title
    : 'New message';
  const data = payload.data && typeof payload.data === 'object'
    ? payload.data
    : {};
  event.waitUntil(self.registration.showNotification(title, {
    body: typeof payload.body === 'string' ? payload.body : '',
    icon: typeof payload.icon === 'string' ? payload.icon : undefined,
    tag: typeof payload.tag === 'string' ? payload.tag : undefined,
    data,
  }));
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const requestedUrl = event.notification.data?.url;
  const relativeUrl = typeof requestedUrl === 'string'
    && requestedUrl.startsWith('/')
    && !requestedUrl.startsWith('//')
    ? requestedUrl
    : '/chat';
  const targetUrl = new URL(relativeUrl, self.location.origin).href;

  event.waitUntil((async () => {
    const windows = await self.clients.matchAll({
      type: 'window',
      includeUncontrolled: true,
    });
    for (const client of windows) {
      if ('navigate' in client) {
        await client.navigate(targetUrl);
      }
      if ('focus' in client) {
        return client.focus();
      }
    }
    return self.clients.openWindow(targetUrl);
  })());
});
