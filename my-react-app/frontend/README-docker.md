# Frontend Docker Setup

## Prerequisites
- Docker installed

## Build the image
Run this command from the `frontend` directory:
```bash
docker build -t my-react-app-frontend .
```

## Run the container
```bash
docker run -p 3000:80 my-react-app-frontend
```

The application will be available at http://localhost:3000.

## Configuration
The backend URLs are configured in `.env` file during build time.
If you need to change them, update `.env` and rebuild the image.
