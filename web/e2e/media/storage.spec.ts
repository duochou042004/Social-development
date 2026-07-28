import { expect, test } from '@playwright/test'
import { API_URL, createUserViaApi, uniqueEmail } from '../support/auth'

test('durable media supports range reads and owner deletion', async ({ request }) => {
  const user = await createUserViaApi(
    request,
    uniqueEmail('media'),
    'Media Owner',
  )
  const authorization = { Authorization: `Bearer ${user.accessToken}` }
  const payload = Buffer.from('durable media', 'utf8')

  const upload = await request.post(`${API_URL}/api/media/upload-file`, {
    headers: authorization,
    multipart: {
      file: {
        name: 'notes.txt',
        mimeType: 'text/plain',
        buffer: payload,
      },
    },
  })
  expect(upload.ok(), await upload.text()).toBeTruthy()
  const uploaded = (await upload.json()) as {
    mediaUrl: string
    fileName: string
    mimeType: string
  }
  expect(uploaded.mediaUrl).toMatch(
    /\/api\/media\/assets\/[0-9a-f-]{36}$/,
  )
  expect(uploaded.fileName).toBe('notes.txt')
  expect(uploaded.mimeType).toBe('text/plain')

  const range = await request.get(uploaded.mediaUrl, {
    headers: { Range: 'bytes=2-5' },
  })
  expect(range.status()).toBe(206)
  expect(range.headers()['content-range']).toBe('bytes 2-5/13')
  expect(range.headers()['content-disposition']).toContain('attachment')
  expect((await range.body()).toString('utf8')).toBe('rabl')

  const head = await request.head(uploaded.mediaUrl)
  expect(head.ok()).toBeTruthy()
  expect(head.headers()['content-length']).toBe(String(payload.length))
  expect(await head.body()).toHaveLength(0)

  const spoofed = await request.post(`${API_URL}/api/media/upload-file`, {
    headers: authorization,
    multipart: {
      file: {
        name: 'report.pdf',
        mimeType: 'application/pdf',
        buffer: Buffer.from('not really a PDF', 'utf8'),
      },
    },
  })
  expect(spoofed.status()).toBe(400)

  const removed = await request.delete(uploaded.mediaUrl, {
    headers: authorization,
  })
  expect(removed.status()).toBe(204)
  expect((await request.get(uploaded.mediaUrl)).status()).toBe(404)
})
