// MongoDB initialization script for messaging database
db = db.getSiblingDB('messaging');

// Create messages collection with indexes
db.createCollection('messages');

// Create indexes for optimal query performance
db.messages.createIndex({ conversationId: 1, createdAt: -1 });
db.messages.createIndex({ senderId: 1 });
db.messages.createIndex({ status: 1 });

// Create compound index for common queries
db.messages.createIndex({ conversationId: 1, status: 1, createdAt: -1 });

print('MongoDB messaging database initialized successfully');
