import React, { type Dispatch, type SetStateAction } from 'react';
import { X, Reply as ReplyIcon, Pencil, Image, Smile, Sticker as StickerIcon, Mic, Send } from 'lucide-react';
import Avatar from './Avatar';
import { default as MediaPicker } from './MediaPicker';
import { default as VoiceRecorder } from './VoiceRecorder';
import type { GroupMember, Message } from '../types';

interface MessageComposerProps {
  canSendInCurrentConversation: boolean;
  replyingTo: Message | null;
  editingMessage: Message | null;
  messageInput: string;
  showVoiceRecorder: boolean;
  showMediaPicker: boolean;
  showMoreOptions: boolean;
  currentConversationId: string | null;
  showMentionSuggestions: boolean;
  mentionSuggestions: GroupMember[];
  setShowVoiceRecorder: Dispatch<SetStateAction<boolean>>;
  setShowMediaPicker: Dispatch<SetStateAction<boolean>>;
  setShowMoreOptions: Dispatch<SetStateAction<boolean>>;
  setShowGifPicker: Dispatch<SetStateAction<boolean>>;
  setShowStickerPicker: Dispatch<SetStateAction<boolean>>;
  cancelReply: () => void;
  handleCancelEdit: () => void;
  handleVoiceRecorded: React.ComponentProps<typeof VoiceRecorder>['onRecordingComplete'];
  handleMediaSelected: React.ComponentProps<typeof MediaPicker>['onMediaSelected'];
  handleSendMessage: (e: React.FormEvent) => void;
  handleInputChange: (value: string) => void;
  handleKeyDown: (e: React.KeyboardEvent<HTMLTextAreaElement>) => void;
  insertMention: (member: GroupMember | 'all') => void;
  sendImageFiles: (conversationId: string, files: File[]) => Promise<void>;
}

// Message input composer (reply/edit indicators, voice/media/gif/sticker buttons,
// text input with mention suggestions, send), extracted verbatim from ChatPage.
// State stays owned by the parent.
export const MessageComposer: React.FC<MessageComposerProps> = ({
  canSendInCurrentConversation,
  replyingTo,
  editingMessage,
  messageInput,
  showVoiceRecorder,
  showMediaPicker,
  showMoreOptions,
  currentConversationId,
  showMentionSuggestions,
  mentionSuggestions,
  setShowVoiceRecorder,
  setShowMediaPicker,
  setShowMoreOptions,
  setShowGifPicker,
  setShowStickerPicker,
  cancelReply,
  handleCancelEdit,
  handleVoiceRecorded,
  handleMediaSelected,
  handleSendMessage,
  handleInputChange,
  handleKeyDown,
  insertMention,
  sendImageFiles,
}) => {
  return (
            <div className="border-t-4 border-black bg-white p-3 sm:p-4 flex-shrink-0">
              {/* Reply Preview */}
              {!canSendInCurrentConversation && (
                <div className="brutal-badge-warning w-full text-center mb-2">
                  Only channel admins can publish posts.
                </div>
              )}

              {replyingTo && (
                <div className="flex items-center gap-2 mb-2 p-2 bg-blue-50 border-l-4 border-blue-500 rounded-r-lg">
                  <span className="text-sm text-gray-600 flex-1 truncate flex items-center gap-1">
                    <ReplyIcon size={14} /> Replying to: {replyingTo.content || 'Media message'}
                  </span>
                  <button onClick={cancelReply} className="text-gray-400 hover:text-gray-600">
                    <X size={16} />
                  </button>
                </div>
              )}
              
              {/* Edit Mode Indicator */}
              {editingMessage && (
                <div className="flex items-center gap-2 mb-2 p-2 bg-yellow-50 border-l-4 border-yellow-500 rounded-r-lg">
                  <span className="text-sm text-gray-600 flex-1 flex items-center gap-1">
                    <Pencil size={14} /> Editing message
                  </span>
                  <button onClick={handleCancelEdit} className="text-gray-400 hover:text-gray-600">
                    <X size={16} />
                  </button>
                </div>
              )}
              
              {/* Voice Recorder */}
              {showVoiceRecorder ? (
                <VoiceRecorder
                  onRecordingComplete={handleVoiceRecorded}
                  onCancel={() => setShowVoiceRecorder(false)}
                />
              ) : (
                <form onSubmit={handleSendMessage} className="relative flex gap-2 items-end">
                  {/* Media Picker Button */}
                  <div className="relative">
                    <button
                      type="button"
                      onClick={() => setShowMediaPicker(!showMediaPicker)}
                      disabled={!canSendInCurrentConversation}
                      className="brutal-btn-white p-2 sm:p-3"
                      title="Attach media"
                    >
                      <Image size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                    </button>
                    {showMediaPicker && (
                      <MediaPicker
                        onMediaSelected={handleMediaSelected}
                        onImageFilesSelected={(files) => {
                          if (currentConversationId) {
                            sendImageFiles(currentConversationId, files);
                          }
                          setShowMediaPicker(false);
                        }}
                        onClose={() => setShowMediaPicker(false)}
                      />
                    )}
                  </div>
                  
                  {/* More Options Dropdown - Mobile only */}
                  <div className="relative sm:hidden">
                    <button
                      type="button"
                      onClick={() => setShowMoreOptions(!showMoreOptions)}
                      disabled={!canSendInCurrentConversation}
                      className="brutal-btn-white p-2"
                      title="More options"
                    >
                      <div className="flex items-center gap-0.5">
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                      </div>
                    </button>
                    {showMoreOptions && (
                      <>
                        <div 
                          className="fixed inset-0 z-40" 
                          onClick={() => setShowMoreOptions(false)}
                        />
                        <div className="absolute bottom-full left-0 mb-2 bg-white border-[3px] border-black rounded-xl shadow-lg z-50 min-w-[160px]">
                          <button
                            type="button"
                            onClick={() => {
                              setShowGifPicker(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors border-b-2 border-black"
                          >
                            <Smile size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Send GIF</span>
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setShowStickerPicker(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors border-b-2 border-black"
                          >
                            <StickerIcon size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Sticker</span>
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setShowVoiceRecorder(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors rounded-b-lg"
                          >
                            <Mic size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Voice</span>
                          </button>
                        </div>
                      </>
                    )}
                  </div>
                  
                  {/* Desktop buttons - Always visible on tablet and up */}
                  <button
                    type="button"
                    onClick={() => setShowGifPicker(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Send GIF"
                  >
                    <Smile size={20} strokeWidth={2.5} />
                  </button>
                  
                  <button
                    type="button"
                    onClick={() => setShowStickerPicker(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Send Sticker"
                  >
                    <StickerIcon size={20} strokeWidth={2.5} />
                  </button>
                  
                  <button
                    type="button"
                    onClick={() => setShowVoiceRecorder(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Voice message"
                  >
                    <Mic size={20} strokeWidth={2.5} />
                  </button>
                  
                  <textarea
                    value={messageInput}
                    onChange={(e) => {
                      handleInputChange(e.target.value);
                    }}
                    onKeyDown={handleKeyDown}
                    disabled={!canSendInCurrentConversation}
                    placeholder={editingMessage ? "Edit..." : "Message..."}
                    className="brutal-input flex-1 resize-none min-h-[42px] max-h-[200px] py-2.5 sm:py-3 text-sm sm:text-base"
                    rows={1}
                    style={{
                      height: 'auto',
                      overflowY: messageInput.split('\n').length > 3 ? 'auto' : 'hidden'
                    }}
                    onInput={(e) => {
                      const target = e.target as HTMLTextAreaElement;
                      target.style.height = 'auto';
                      target.style.height = Math.min(target.scrollHeight, 200) + 'px';
                    }}
                  />
                  {showMentionSuggestions && (
                    <div className="absolute bottom-20 left-4 right-4 sm:left-72 sm:right-24 z-50 brutal-card bg-white max-h-60 overflow-y-auto">
                      <button type="button" onClick={() => insertMention('all')} className="w-full text-left p-2 font-black hover:bg-blue-50 border-b-2 border-black">
                        @all · mention everyone
                      </button>
                      {mentionSuggestions.map(member => (
                        <button key={member.userId} type="button" onClick={() => insertMention(member)} className="w-full text-left p-2 hover:bg-yellow-50 flex items-center gap-2">
                          <Avatar user={{ id: member.userId, displayName: member.displayName, avatarUrl: member.avatarUrl, phoneNumber: '', createdAt: member.joinedAt }} size="sm" />
                          <span className="font-bold">{member.displayName}</span>
                          <span className="text-xs font-bold text-gray-500">{member.role}</span>
                        </button>
                      ))}
                    </div>
                  )}
                  <button
                    type="submit"
                    disabled={!messageInput.trim() || !canSendInCurrentConversation}
                    className="brutal-btn-primary px-4 sm:px-8 flex items-center gap-1.5 sm:gap-2 h-[42px] sm:h-[48px] text-sm sm:text-base flex-shrink-0"
                  >
                    <span className="hidden sm:inline">{editingMessage ? 'Save' : 'Send'}</span>
                    <Send size={16} strokeWidth={2.5} className="sm:w-[18px] sm:h-[18px]" />
                  </button>
                </form>
              )}
            </div>
  );
};
