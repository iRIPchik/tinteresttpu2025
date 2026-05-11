const fs = require('fs');
const path = 'src/pages/EditProfile/EditProfile.js';
let content = fs.readFileSync(path, 'utf8');

const marker = '{/* Left Fields */}';
const idx = content.indexOf(marker);
if (idx === -1) {
  console.log('MARKER NOT FOUND');
  process.exit(1);
}

const insert = `
                {/* Theme toggle + Edit profile link */}
                <div className="profile-card__edit-row">
                  <button
                    className={\`profile-card__switch \${isDarkTheme ? 'is-on' : 'is-off'}\`}
                    type="button"
                    aria-label="Переключатель темы"
                    aria-pressed={isDarkTheme}
                    onClick={() => setIsDarkTheme((current) => !current)}
                  >
                    <span />
                  </button>
                  <Link to="/edit-profile" className="profile-card__edit">
                    <svg width="20" height="20" viewBox="0 0 20 20" fill="none" aria-hidden>
                      <path d={EDIT_ICON_PATH} fill="currentColor" />
                    </svg>
                    <span>Редактировать профиль</span>
                  </Link>
                </div>

`;

content = content.slice(0, idx) + insert + content.slice(idx);
fs.writeFileSync(path, content);
console.log('OK: Inserted edit-row before Left Fields');
