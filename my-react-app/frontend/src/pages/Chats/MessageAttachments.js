import React from 'react';

/** Displays the existing message attachment layouts with or without a caption. */
export default function MessageAttachments({
  attachmentUrls,
  text,
  isOutgoing,
  isRead,
  timeLabel,
  onImageLoad,
  onOpen,
}) {
  if (attachmentUrls.length === 0) return null;

  const hasText = !!text;
  const singleImage = attachmentUrls.length === 1;
  const displayedImages = attachmentUrls.slice(0, 4);
  const gridSize = displayedImages.length;
  const remainingCount = attachmentUrls.length - 4;
  const status = isRead ? 'is-read' : 'is-unread';

  return (
    <div className={`chats-attachment-group ${isOutgoing ? 'is-outgoing' : 'is-incoming'}`}>
      <div
        className={`message-media-container ${!hasText ? 'is-textless' : ''} ${hasText ? 'has-text' : ''}`}
        onClick={singleImage ? () => onOpen(attachmentUrls, 0) : undefined}
      >
        {singleImage ? (
          <img onLoad={onImageLoad} src={attachmentUrls[0]} alt="attachment" className="message-media-single" />
        ) : (
          <div className={`collage-grid-${gridSize}`}>
            {displayedImages.map((url, index) => (
              <div
                className={`collage-tile${gridSize === 3 && index === 0 ? ' tile-main' : ''}`}
                key={index}
                onClick={() => onOpen(attachmentUrls, index)}
              >
                <img onLoad={onImageLoad} src={url} alt={`attachment ${index}`} />
                {index === 3 && remainingCount > 0 && (
                  <div className="message-media-blur-overlay">+{remainingCount + 1}</div>
                )}
              </div>
            ))}
          </div>
        )}
        {!hasText && (
          <div className="message-media-shutter">
            <div className="message-media-time">
              <span>{timeLabel}</span>
              {isOutgoing && <i className={`message-media-check-icon bi bi-check2-all ${status}`}></i>}
            </div>
          </div>
        )}
      </div>
      {hasText && (
        <div className={`chats-bubble ${isOutgoing ? 'is-outgoing' : 'is-incoming'} attached-text-bubble`}>
          <p className="chats-bubble-text">{text}</p>
          <div className="chats-bubble-meta">
            <span className="chats-bubble-time">{timeLabel}</span>
            {isOutgoing && <i className={`chats-bubble-status bi bi-check2-all ${status}`}></i>}
          </div>
        </div>
      )}
    </div>
  );
}
