import { test, expect } from '@playwright/test'
import { API_URL, createUserViaApi, uniqueEmail } from '../support/auth'
import { uniqueDisplayName } from '../support/chat'

test.describe('Scheduled channel posts', () => {
  test('an unpublished scheduled post is absent from history, search, and previews', async ({
    request,
  }) => {
    const owner = await createUserViaApi(
      request,
      uniqueEmail('channel-owner'),
      uniqueDisplayName('ChannelOwner'),
    )
    const headers = { Authorization: `Bearer ${owner.accessToken}` }
    const channelName = `Scheduled-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`

    const createChannel = await request.post(`${API_URL}/api/channels`, {
      headers,
      data: { name: channelName, isPublic: true },
    })
    expect(createChannel.ok(), `create channel failed with ${createChannel.status()}`).toBeTruthy()
    const channel = (await createChannel.json()) as { id: string; conversationId: string }

    const secret = `unpublished-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`
    const createPost = await request.post(`${API_URL}/api/channels/${channel.id}/posts`, {
      headers,
      data: {
        content: secret,
        type: 'text',
        scheduledAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      },
    })
    expect(createPost.ok(), `create scheduled post failed with ${createPost.status()}`).toBeTruthy()
    const scheduled = (await createPost.json()) as { id: string; isScheduled: boolean }
    expect(scheduled.isScheduled).toBe(true)

    const history = await request.get(`${API_URL}/api/messages/${channel.conversationId}`, {
      headers,
    })
    expect(history.ok(), `history failed with ${history.status()}`).toBeTruthy()
    const messages = (await history.json()) as Array<{ id: string; content?: string }>
    expect(messages).not.toContainEqual(expect.objectContaining({ id: scheduled.id }))

    const search = await request.get(
      `${API_URL}/api/messages/${channel.conversationId}/search`,
      { headers, params: { q: secret } },
    )
    expect(search.ok(), `search failed with ${search.status()}`).toBeTruthy()
    expect((await search.json()) as unknown[]).toHaveLength(0)

    const conversations = await request.get(`${API_URL}/api/conversations`, { headers })
    expect(conversations.ok(), `conversations failed with ${conversations.status()}`).toBeTruthy()
    const channelConversation = (
      (await conversations.json()) as Array<{
        id: string
        lastMessage?: { id: string; content?: string } | null
      }>
    ).find((conversation) => conversation.id === channel.conversationId)
    expect(channelConversation?.lastMessage?.id).not.toBe(scheduled.id)
  })
})
