import React, { useState } from 'react';
import './UiPreview.css';

function UiPreview() {
  const [isActive, setIsActive] = useState(false);

  return (
    <main className="ui-preview">
      <div className="ui-preview__panel">
        <p className="ui-preview__label">
          Хобби
        </p>

        <div className="ui-preview__chips">
          <button type="button" className="interest-chip">
            Хоббихорсинг
          </button>

          <button
            type="button"
            className="interest-chip"
            aria-pressed={isActive}
            onClick={() => setIsActive((prev) => !prev)}
          >
            {isActive ? 'Настолки (active)' : 'Настолки'}
          </button>

          <button type="button" className="interest-chip interest-chip--active">
            Фотография
          </button>
        </div>
      </div>
    </main>
  );
}

export default UiPreview;
