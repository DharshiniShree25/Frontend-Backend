# SCAD NAV — AWS Serverless Backend (API Gateway + Lambda + S3 + DynamoDB)

Deploy live photo/video environment capture & shared classrooms across all phones using AWS SAM:

## Prerequisites
- [AWS CLI](https://aws.amazon.com/cli/) configured (`aws configure`)
- [AWS SAM CLI](https://docs.aws.amazon.com/serverless-application-model/latest/developerguide/install-sam-cli.html)

## Deploy in 2 Commands
```bash
cd AWSBackend
sam build
sam deploy --guided
```

When deployment finishes, copy the **`PlacesApiUrl`** output (e.g. `https://abc123.execute-api.ap-south-1.amazonaws.com`).

## Connect in the Phone App
1. Open **SCAD NAV** -> **Settings** -> **Online & AWS Cloud** -> **AWS API Endpoint URL**.
2. Paste `PlacesApiUrl` and save.
3. Open **Capture classroom / environment**, snap photos or record a 5-second video scan, and save — every student connected to that AWS endpoint receives the new room, subject, and camera visual recognition hashes automatically.
