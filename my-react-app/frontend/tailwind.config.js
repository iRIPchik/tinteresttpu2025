module.exports = {
  content: [
    "./src/**/*.{js,jsx,ts,tsx}",
  ],
  theme: {
    extend: {
      fontFamily: {
        'tt-norms': ['TT Norms Pro', 'sans-serif'],
        sans: ['TT Norms Pro', 'sans-serif'],
      },
      height: {
        'app-logo': '380px',
      },
      width: {
        'app-logo': '466px',
      },
      objectPosition: {
        'app-logo': 'contain',
      },
    },
  },
  plugins: [],
}