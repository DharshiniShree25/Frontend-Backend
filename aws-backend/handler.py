import base64
import json
import os
import time
import boto3
from boto3.dynamodb.conditions import Attr

dynamodb = boto3.resource("dynamodb")
s3 = boto3.client("s3")
TABLE_NAME = os.environ["PLACES_TABLE"]
BUCKET_NAME = os.environ["MEDIA_BUCKET"]
table = dynamodb.Table(TABLE_NAME)


def _resp(status, body):
    return {
        "statusCode": status,
        "headers": {
            "Content-Type": "application/json",
            "Access-Control-Allow-Origin": "*",
            "Access-Control-Allow-Headers": "Content-Type",
            "Access-Control-Allow-Methods": "GET,POST,DELETE,OPTIONS",
        },
        "body": json.dumps(body),
    }


def lambda_handler(event, context):
    method = event.get("requestContext", {}).get("http", {}).get("method", "GET").upper()
    path = event.get("rawPath", "/")

    if method == "OPTIONS":
        return _resp(200, {"ok": True})

    if method == "GET" and path.rstrip("/") == "/places":
        items = table.scan().get("Items", [])
        return _resp(200, {"places": items})

    if method == "POST" and path.rstrip("/") == "/media-upload-url":
        body = json.loads(event.get("body") or "{}")
        place_id = body.get("placeId") or f"place_{int(time.time())}"
        file_name = body.get("fileName") or f"{place_id}.png"
        content_type = body.get("contentType") or "image/png"
        key = f"places/{place_id}/{file_name}"
        upload_url = s3.generate_presigned_url(
            "put_object",
            Params={"Bucket": BUCKET_NAME, "Key": key, "ContentType": content_type},
            ExpiresIn=300,
        )
        public_url = s3.generate_presigned_url(
            "get_object",
            Params={"Bucket": BUCKET_NAME, "Key": key},
            ExpiresIn=604800,
        )
        return _resp(200, {"uploadUrl": upload_url, "publicUrl": public_url, "key": key})

    if method == "POST" and path.rstrip("/") == "/places":
        body = json.loads(event.get("body") or "{}")
        place = body.get("place") or body
        place_id = place.get("id")
        if not place_id:
            return _resp(400, {"ok": False, "message": "Missing place.id"})

        photo_b64 = body.get("photoBase64") or ""
        media_url = place.get("cloudMediaUrl") or ""
        if photo_b64 and not media_url:
            raw_bytes = base64.b64decode(photo_b64)
            key = f"places/{place_id}/{place_id}.png"
            s3.put_object(Bucket=BUCKET_NAME, Key=key, Body=raw_bytes, ContentType="image/png")
            media_url = f"s3://{BUCKET_NAME}/{key}"
            place["cloudMediaUrl"] = media_url

        table.put_item(Item=place)
        return _resp(200, {"ok": True, "mediaUrl": media_url, "message": "Saved to DynamoDB & S3"})

    if method == "DELETE" and "/places/" in path:
        place_id = path.rstrip("/").split("/")[-1]
        table.delete_item(Key={"id": place_id})
        try:
            s3.delete_object(Bucket=BUCKET_NAME, Key=f"places/{place_id}/{place_id}.png")
        except Exception:
            pass
        return _resp(200, {"ok": True})

    return _resp(404, {"ok": False, "message": "Not found"})
