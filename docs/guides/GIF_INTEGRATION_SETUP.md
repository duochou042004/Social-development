# GIF Integration Setup Guide

## Overview
The messaging app now supports GIF integration using the Giphy API. Users can search and send GIFs directly in chat conversations.

## Features Implemented
- ✅ GIF search with Giphy API
- ✅ Trending GIFs display
- ✅ GIF picker modal UI with Brutal design
- ✅ Real-time GIF search with debouncing (500ms)
- ✅ Send GIFs as message type 'gif'
- ✅ Backend proxy for Giphy API (security best practice)

## How to Get a Giphy API Key

### Step 1: Create a Giphy Account
1. Visit [Giphy Developers](https://developers.giphy.com/)
2. Click "Create an Account" or "Sign In" if you already have one

### Step 2: Create an App
1. After logging in, go to [Dashboard](https://developers.giphy.com/dashboard/)
2. Click "Create an App"
3. Choose "API" option (not SDK)
4. Fill in the app details:
   - **App Name**: MessagingApp (or your app name)
   - **App Description**: A modern messaging application with GIF support
   - **Website/URL**: http://localhost:5173 (or your production URL)
5. Check the terms and conditions box
6. Click "Create App"

### Step 3: Get Your API Key
1. Once created, you'll see your **API Key** in the dashboard
2. Copy the API key (it looks like: `abc123xyz456...`)

### Step 4: Add API Key to Your App

#### For Development:
Edit `/src/MessagingApp.Api/appsettings.Development.json`:
```json
{
  "GiphySettings": {
    "ApiKey": "YOUR_ACTUAL_GIPHY_API_KEY_HERE"
  }
}
```

#### For Production:
Edit `/src/MessagingApp.Api/appsettings.json`:
```json
{
  "GiphySettings": {
    "ApiKey": "YOUR_ACTUAL_GIPHY_API_KEY_HERE"
  }
}
```

**Note**: Never commit actual API keys to version control! For production, use environment variables or Azure Key Vault.

## API Rate Limits

### Free Tier (Beta Key):
- **42 Requests/Hour**
- Good for development and testing

### Production Key (Free):
- **Request a Production Key** from Giphy dashboard
- Higher rate limits
- Better for production use

## Testing the Integration

### 1. Start the Backend
```bash
cd /home/name/Project/View/src/MessagingApp.Api
dotnet run
```

### 2. Start the Frontend
```bash
cd /home/name/Project/View/web
npm run dev
```

### 3. Test GIF Features
1. Open a conversation
2. Click the 😊 (Smile) icon in the message input toolbar
3. See trending GIFs load automatically
4. Type a search query (e.g., "happy", "cat", "party")
5. Click a GIF to send it in the conversation
6. GIF should appear in the chat bubble

## Architecture

### Backend (C# .NET)
- **GifsController.cs**: Proxy controller for Giphy API
  - `GET /api/gifs/search?q={query}&limit={limit}` - Search GIFs
  - `GET /api/gifs/trending?limit={limit}` - Get trending GIFs
- **Benefits of Backend Proxy**:
  - API key stays secure (not exposed to frontend)
  - Can add rate limiting per user
  - Can cache responses
  - Can filter inappropriate content

### Frontend (React + TypeScript)
- **GifPicker.tsx**: Modal component for GIF selection
  - Search input with 500ms debounce
  - Grid display of GIFs
  - Lazy loading images
  - Trending tab by default
- **ChatPage.tsx**: Integrated GIF picker button
  - Smile icon button in message toolbar
  - Sends GIF URL as message type 'gif'
- **api.ts**: API service methods
  - `searchGifs(query, limit)`
  - `getTrendingGifs(limit)`

## Message Type Structure

When a GIF is sent, the message has this structure:
```json
{
  "type": "gif",
  "mediaUrl": "https://media.giphy.com/media/abc123/giphy.gif",
  "content": null
}
```

The `MediaMessageBubble` component handles rendering GIF messages.

## Security Considerations

1. **API Key Protection**: Never expose API key to frontend
2. **Rate Limiting**: Implement rate limiting on backend endpoints
3. **Content Filtering**: Giphy API uses `rating=g` (family-friendly)
4. **CORS**: Backend proxy eliminates CORS issues

## Troubleshooting

### Issue: "Giphy API key not configured"
**Solution**: Make sure you've added your API key to `appsettings.Development.json`

### Issue: GIFs not loading
**Solutions**:
- Check browser console for errors
- Verify backend is running on port 5071
- Verify API key is valid
- Check Giphy API rate limits

### Issue: "Failed to fetch GIFs"
**Solutions**:
- Check internet connection
- Verify Giphy API is not down (https://status.giphy.com/)
- Check backend logs for errors

## Future Enhancements

Potential improvements for GIF integration:

1. **GIF Favorites**: Save favorite GIFs per user
2. **Recent GIFs**: Show recently used GIFs
3. **Categories**: Browse GIFs by category (Reactions, Animals, etc.)
4. **Auto-play Control**: Option to disable auto-play
5. **GIF Size Options**: Choose between small/medium/large GIFs
6. **Advanced Search**: Filter by rating, language, etc.

## REQ-GIF-001 Completion

✅ **All requirements from messaging-mvp-doc2.md completed:**
- Tap GIF icon to open picker
- Search GIFs by keywords
- Preview GIFs in picker
- Select GIF to send
- GIF URL stored (not uploaded)
- Message type = "gif"
- Integration with Giphy API

## Resources

- [Giphy API Documentation](https://developers.giphy.com/docs/api)
- [Giphy API Endpoints](https://developers.giphy.com/docs/api/endpoint)
- [Giphy Content Guidelines](https://support.giphy.com/hc/en-us/articles/360020027752-GIPHY-Content-Guidelines)
