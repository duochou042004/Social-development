import React, { type Dispatch, type SetStateAction } from 'react';
import { AlertCircle, Check, CheckCheck, Clock, Eye, FileText, Forward, ImageIcon, Music, Reply as ReplyIcon, Video, MessageSquare, Trash2 } from 'lucide-react';
import Avatar from './Avatar';
import DateSeparator from './DateSeparator';
import MediaMessageBubble from './MediaMessageBubble';
import { ReactionsDisplay } from './ReactionPicker';
import { SwipeableMessage } from './SwipeableMessage';
import { MessageListSkeleton } from './LoadingSkeleton';
import { TypingIndicator } from './TypingIndicator';
import { groupMessagesByDate, formatMessageTime, isUnsent } from '../utils';
import type { ConversationListItem, GroupMember, Message, User } from '../types';

interface MessageListProps {
  messages: Message[];
  user: User | null;
  currentConversation: ConversationListItem;
  groupMembers: GroupMember[];
  getMessageSender: (message: Message) => User | undefined;
  openReadReceipts: (message: Message) => void;
  typingUsersInCurrentConv: string[];
  searchHighlightedMessages: Set<string>;
  loadingMessages: boolean;
  loadingMoreMessages: boolean;
  replyToMessage: (message: Message) => void;
  deleteMessage: (messageId: string, deleteForEveryone: boolean) => void;
  retryMessage: (messageId: string) => void;
  messagesContainerRef: React.RefObject<HTMLDivElement | null>;
  messagesEndRef: React.RefObject<HTMLDivElement | null>;
  setToastMessage: Dispatch<SetStateAction<string | null>>;
  setViewingImage: Dispatch<SetStateAction<Message | null>>;
  handleScroll: () => void;
  handleReaction: (messageId: string, emoji: string) => void;
  handleJumpToMessage: (messageId: string) => void;
  handleDoubleTap: (messageId: string) => void;
  handleContextMenu: (e: React.MouseEvent, message: Message) => void;
  renderMessageText: (message: Message) => React.ReactNode;
}

// Scrollable message list (date separators, message bubbles with media/reactions/
// status, typing indicator), extracted verbatim from ChatPage. State stays owned
// by the parent.
export const MessageList: React.FC<MessageListProps> = ({
  messages,
  user,
  currentConversation,
  groupMembers,
  getMessageSender,
  openReadReceipts,
  typingUsersInCurrentConv,
  searchHighlightedMessages,
  loadingMessages,
  loadingMoreMessages,
  replyToMessage,
  deleteMessage,
  retryMessage,
  messagesContainerRef,
  messagesEndRef,
  setToastMessage,
  setViewingImage,
  handleScroll,
  handleReaction,
  handleJumpToMessage,
  handleDoubleTap,
  handleContextMenu,
  renderMessageText,
}) => {
  return (
            <div 
              ref={messagesContainerRef}
              onScroll={handleScroll}
              style={{ overflowAnchor: 'auto' }}
              className="flex-1 overflow-y-auto p-3 sm:p-6 space-y-4"
            >
              {loadingMoreMessages && (
                <div className="text-center">
                  <div className="brutal-badge-warning inline-block">Loading more...</div>
                </div>
              )}
              
              {loadingMessages ? (
                <MessageListSkeleton />
              ) : messages.length > 0 ? (
                <>
                  {groupMessagesByDate(messages).map((group, groupIndex) => (
                    <React.Fragment key={`group-${groupIndex}`}>
                      <DateSeparator date={group.date} />
                      {group.messages.map((message: Message, msgIndex: number) => {
                        const isOwn = message.senderId === user?.id;
                        const isDeletedForMe = message.deletedForUsers?.includes(user?.id || '');
                        const isDeletedForAll = message.isDeletedForEveryone;

                        // Album grouping: collapse consecutive same-album image messages
                        // (a failed image stays separate, so it can be retried)
                        const albumIdOf = (m?: Message) => m?.status === 'failed' ? undefined : m?.metadata?.albumId;
                        const albumId = albumIdOf(message);
                        let albumImages: Message[] | undefined;
                        if (albumId && message.type === 'image') {
                          const prev = group.messages[msgIndex - 1];
                          if (albumIdOf(prev) === albumId && prev.senderId === message.senderId) {
                            return null;
                          }
                          const collected: Message[] = [message];
                          for (let k = msgIndex + 1; k < group.messages.length; k++) {
                            const next = group.messages[k];
                            if (albumIdOf(next) === albumId && next.senderId === message.senderId && next.type === 'image') {
                              collected.push(next);
                            } else {
                              break;
                            }
                          }
                          if (collected.length > 1) albumImages = collected;
                        }

                        if (isDeletedForMe || isDeletedForAll) {
                          return (
                            <div key={message.id} id={`message-${message.id}`} className={`flex ${isOwn ? 'justify-end' : 'justify-start'}`}>
                              <div className="message-bubble-deleted max-w-md italic text-gray-500 flex items-center gap-2 px-3 py-2 rounded-2xl border-2 border-dashed border-gray-300 bg-gray-50">
                                <Trash2 size={14} />
                                <span>{isDeletedForAll ? 'Tin nhắn đã bị thu hồi' : 'Bạn đã xóa tin nhắn này'}</span>
                              </div>
                            </div>
                          );
                        }

                        if (message.isSystemMessage) {
                          return (
                            <div key={message.id} id={`message-${message.id}`} className="flex justify-center my-3">
                              <div className="rounded-full border-2 border-black bg-gray-100 px-4 py-1 text-xs font-black text-gray-700 shadow-brutal-sm">
                                {message.content}
                              </div>
                            </div>
                          );
                        }

                        return (
                          <SwipeableMessage
                            key={message.id}
                            onSwipeRight={() => {
                              replyToMessage(message);
                              setToastMessage('Swipe to reply');
                              setTimeout(() => setToastMessage(null), 1500);
                            }}
                            onSwipeLeft={() => {
                              if (isOwn) {
                                if (window.confirm('Delete this message?')) {
                                  deleteMessage(message.id, false);
                                }
                              }
                            }}
                            enableRightSwipe={true}
                            enableLeftSwipe={isOwn}
                            isOwn={isOwn}
                          >
                          <div
                            id={`message-${message.id}`}
                            className={`flex ${isOwn ? 'justify-end' : 'justify-start'} group ${searchHighlightedMessages.has(message.id) ? 'search-highlight' : ''}`}
                            onContextMenu={(e) => handleContextMenu(e, message)}
                            onClick={() => handleDoubleTap(message.id)}
                          >
                            {!isOwn && (
                              <Avatar user={currentConversation.type === 'Group' || currentConversation.type === 'Channel' ? getMessageSender(message) : currentConversation.otherUser} size="sm" className="mr-2 mt-1" />
                            )}
                            <div className="relative">
                              <div
                                className={`${
                                  isOwn
                                    ? 'message-bubble-sent max-w-md'
                                    : 'message-bubble-received max-w-md'
                                } cursor-pointer select-none`}
                              >
                                {/* Forward indicator */}
                                {!isOwn && (currentConversation.type === 'Group' || currentConversation.type === 'Channel') && (
                                  <p className="text-xs font-black mb-1 text-blue-700">
                                    {getMessageSender(message)?.displayName || 'Member'}
                                  </p>
                                )}

                                {message.isForwarded && (
                                  <div className="flex items-center gap-1 mb-1 text-xs opacity-60 italic">
                                    <Forward size={12} />
                                    <span>Forwarded</span>
                                  </div>
                                )}
                                
                                {/* Reply indicator - inside bubble */}
                                {message.replyToMessageId && message.replyToMessage && (
                                  <button
                                    type="button"
                                    onClick={(e) => {
                                      e.stopPropagation();
                                      if (message.replyToMessageId) {
                                        handleJumpToMessage(message.replyToMessageId);
                                      }
                                    }}
                                    className={`block w-full text-left mb-2 pb-2 border-l-3 pl-2 hover:opacity-90 transition-opacity ${
                                    isOwn 
                                      ? 'border-white/40' 
                                      : 'border-gray-400'
                                  }`}>
                                    <div className="flex items-start gap-1.5 opacity-75">
                                      <ReplyIcon size={14} className="mt-0.5 flex-shrink-0" />
                                      <div className="flex-1 min-w-0">
                                        <p className="font-bold text-xs">
                                          {message.replyToMessage.senderId === user?.id
                                            ? 'You'
                                            : (currentConversation.type === 'Group' || currentConversation.type === 'Channel'
                                                ? (groupMembers.find(m => m.userId === message.replyToMessage?.senderId)?.displayName
                                                    || message.replyToMessage.senderDisplayName
                                                    || 'Member')
                                                : currentConversation.otherUser?.displayName)}
                                        </p>
                                        <div className="flex items-center gap-1 mt-0.5">
                                          {message.replyToMessage.type === 'image' && (
                                            <>
                                              <ImageIcon size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Photo</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'video' && (
                                            <>
                                              <Video size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Video</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'voice' && (
                                            <>
                                              <Music size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Voice message</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'file' && (
                                            <>
                                              <FileText size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">
                                                {message.replyToMessage.metadata?.fileName || 'File'}
                                              </p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'text' && (
                                            <p className="truncate text-xs opacity-90">
                                              {message.replyToMessage.content || 'Message'}
                                            </p>
                                          )}
                                        </div>
                                      </div>
                                    </div>
                                  </button>
                                )}
                                
                                {/* Media content */}
                                {message.type !== 'text' && message.mediaUrl && (
                                  <div className="mb-2">
                                    <MediaMessageBubble 
                                      message={message} 
                                      isOwn={isOwn}
                                      albumImages={albumImages}
                                      onImageClick={(msg) => setViewingImage(msg)}
                                    />
                                  </div>
                                )}
                                
                                {/* Text content */}
                                {message.content && !message.isSystemMessage && (
                                  <p className="break-words">
                                    {renderMessageText(message)}
                                  </p>
                                )}
                                
                                <div className="flex items-center justify-between gap-2 mt-1">
                                  <p className="text-xs opacity-70 font-bold">
                                    {formatMessageTime(message.createdAt)}
                                    {message.isEdited && <span className="ml-1">(edited)</span>}
                                  </p>
                                  {isOwn && (currentConversation.type === 'OneToOne' || isUnsent(message)) && (
                                    <span className="text-xs font-bold flex items-center" title={
                                      message.status === 'pending' ? 'Pending' :
                                      message.status === 'retrying' ? 'Retrying' :
                                      message.status === 'failed' ? 'Not sent' :
                                      message.status === 'sending' ? 'Đang gửi' :
                                      message.status === 'sent' ? 'Đã gửi' :
                                      message.status === 'delivered' ? 'Đã nhận' :
                                      message.status === 'read' ? 'Đã xem' : ''
                                    }>
                                      {(message.status === 'pending' || message.status === 'retrying') && <Clock size={12} className="text-orange-500" />}
                                      {message.status === 'failed' && <AlertCircle size={12} className="text-red-600" />}
                                      {message.status === 'sending' && <Clock size={12} className="text-gray-400" />}
                                      {message.status === 'sent' && <Check size={12} className="text-gray-400" />}
                                      {message.status === 'delivered' && <CheckCheck size={12} className="text-gray-600" />}
                                      {message.status === 'read' && <CheckCheck size={12} className="text-blue-500" />}
                                    </span>
                                  )}
                                  {isOwn && currentConversation.type === 'Channel' && typeof message.viewCount === 'number' && (
                                    <span className="text-xs font-bold text-gray-600">{message.viewCount} views</span>
                                  )}
                                  {(currentConversation.type === 'Group' || currentConversation.type === 'Channel') && (isOwn || currentConversation.currentUserRole === 'Owner' || currentConversation.currentUserRole === 'Admin') && (
                                    <button
                                      type="button"
                                      onClick={(event) => {
                                        event.stopPropagation();
                                        openReadReceipts(message);
                                      }}
                                      className="text-xs font-black text-gray-600 hover:text-black flex items-center gap-1"
                                    >
                                      <Eye size={12} /> {message.viewedBy?.length || 0}
                                    </button>
                                  )}
                                </div>
                                {isOwn && message.status === 'failed' && (
                                  <div className="mt-1 flex items-center gap-3 text-xs font-bold text-red-600">
                                    <span>Not sent</span>
                                    <button type="button" className="underline" onClick={(event) => {
                                      event.stopPropagation();
                                      retryMessage(message.id);
                                    }}>
                                      Retry
                                    </button>
                                    <button type="button" className="underline" onClick={(event) => {
                                      event.stopPropagation();
                                      deleteMessage(message.id, false);
                                    }}>
                                      Discard
                                    </button>
                                  </div>
                                )}
                              </div>
                              
                              {/* Reactions */}
                              {message.reactions && message.reactions.length > 0 && (
                                <ReactionsDisplay
                                  reactions={message.reactions}
                                  currentUserId={user?.id || ''}
                                  onReactionClick={(emoji) => handleReaction(message.id, emoji)}
                                  isOwn={isOwn}
                                />
                              )}
                            </div>
                          </div>
                          </SwipeableMessage>
                        );
                      })}
                    </React.Fragment>
                  ))}
                </>
              ) : (
                <div className="text-center py-12">
                  <div className="flex justify-center mb-2">
                    <MessageSquare size={64} strokeWidth={2.5} className="text-gray-400" />
                  </div>
                  <p className="font-bold text-xl text-gray-700">Start the conversation!</p>
                  <p className="text-sm text-gray-500 font-medium">Send your first message</p>
                </div>
              )}

              {/* Typing Indicator */}
              <TypingIndicator
                typingUserIds={typingUsersInCurrentConv}
                conversationType={currentConversation?.type}
                groupMembers={groupMembers}
              />

              <div ref={messagesEndRef} />
            </div>
  );
};
