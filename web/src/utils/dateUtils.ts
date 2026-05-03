export const formatMessageDate = (date: Date | string): string => {
  const messageDate = new Date(date);
  const today = new Date();
  const yesterday = new Date(today);
  yesterday.setDate(yesterday.getDate() - 1);

  // Reset time to compare dates only
  const resetTime = (d: Date) => {
    d.setHours(0, 0, 0, 0);
    return d;
  };

  const messageDateOnly = resetTime(new Date(messageDate));
  const todayDateOnly = resetTime(new Date(today));
  const yesterdayDateOnly = resetTime(new Date(yesterday));

  if (messageDateOnly.getTime() === todayDateOnly.getTime()) {
    return 'Today';
  } else if (messageDateOnly.getTime() === yesterdayDateOnly.getTime()) {
    return 'Yesterday';
  } else {
    // Format as DD/MM/YYYY
    const day = messageDate.getDate().toString().padStart(2, '0');
    const month = (messageDate.getMonth() + 1).toString().padStart(2, '0');
    const year = messageDate.getFullYear();
    return `${day}/${month}/${year}`;
  }
};

export const groupMessagesByDate = <T extends { id: string; createdAt: Date | string }>(messages: T[]) => {
  const groups: Array<{ date: string; messages: T[] }> = [];
  let currentDate = '';
  let currentGroup: T[] = [];

  messages.forEach((message) => {
    const messageDate = formatMessageDate(message.createdAt);
    
    if (messageDate !== currentDate) {
      if (currentGroup.length > 0) {
        groups.push({ date: currentDate, messages: currentGroup });
      }
      currentDate = messageDate;
      currentGroup = [message];
    } else {
      currentGroup.push(message);
    }
  });

  if (currentGroup.length > 0) {
    groups.push({ date: currentDate, messages: currentGroup });
  }

  return groups;
};

export const formatMessageTime = (date: Date | string): string => {
  const messageDate = new Date(date);
  return messageDate.toLocaleTimeString([], {
    hour: '2-digit',
    minute: '2-digit',
  });
};
