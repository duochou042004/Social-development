import React from 'react';

interface DateSeparatorProps {
  date: string;
}

const DateSeparator: React.FC<DateSeparatorProps> = ({ date }) => {
  return (
    <div className="flex items-center justify-center my-4">
      <div className="brutal-badge-warning px-4 py-1 text-sm font-bold">
        {date}
      </div>
    </div>
  );
};

export default DateSeparator;
