# ZKTeco K40 Attendance Middleware API

A .NET 6 Web API middleware for integrating ZKTeco K40 attendance devices with SQL Server databases.

This project acts as a bridge between ZKTeco attendance devices and enterprise applications by receiving attendance logs, managing device communication, storing commands, and synchronizing employee attendance records.

---

## Features

### Device Communication

* Supports ZKTeco K40 attendance devices
* Handles device heartbeat requests
* Processes attendance log uploads
* Sends queued commands to devices
* Stores command execution results

### Attendance Management

* Stores raw attendance logs
* Generates daily attendance records
* Supports multiple devices
* Tracks employee check-in and check-out times
* Prevents duplicate attendance entries

### Device Management

* Auto device registration
* Device online/offline monitoring
* Last seen tracking
* Multi-device support

### Command Queue System

* Queue commands for devices
* Track command execution status
* Store device responses
* Retry failed commands

---

# Architecture

```text
+-----------------------+
|  ZKTeco K40 Device    |
+-----------+-----------+
            |
            | HTTP
            |
            v

+-----------------------+
| ASP.NET Core API      |
| Middleware Layer      |
+-----------+-----------+
            |
            |
            v

+-----------------------+
| Business Services     |
+-----------+-----------+
            |
            |
            v

+-----------------------+
| SQL Server Database   |
+-----------------------+
```

---

# Device Communication Flow

## 1. Device Startup

```text
Device Power On
      |
      v
GET /iclock/getrequest
      |
      v
Device Registration
      |
      v
Heartbeat Started
```

---

## 2. Heartbeat Process

```text
Device
   |
   | GET /iclock/getrequest
   |
   v
API Checks Command Queue
   |
   +---- No Command ----> OK
   |
   +---- Command Found --> Return Command
```

---

## 3. Attendance Upload Process

```text
Employee Punch
       |
       v
Device Stores Record
       |
       v
POST /iclock/cdata
       |
       v
API Saves Raw Log
       |
       v
Attendance Processing
       |
       v
Daily Attendance Update
```

---

## Supported Device Endpoints

The K40 device only communicates using fixed endpoints.

### GET

```http
GET /iclock/getrequest
```

Purpose:

* Device heartbeat
* Command polling
* Device registration

---

### POST/GET

```http
POST/GET /iclock/cdata
```

Purpose:

* Attendance logs
* Device events
* User information uploads

---

### POST

```http
POST /iclock/devicecmd
```

Purpose:

* Command execution results
* Device acknowledgements

---

## Project Structure

```text
Solution
│
├── attendance
│   ├── Controllers
│   ├── Middleware
│   └── Program.cs
│
├── Services
│   ├── Device Services
│   ├── Command Services
|   └── UnitOfWork
│
├── Models
│
└── Helper
```

---

# Database Tables

## Devices

Stores registered attendance devices.

```sql
Device
(
    Id,
    DeviceSN,
    DeviceName,
    FirmwareVersion,
    LastSeen,
    IsOnline
)
```

---

## AttendanceLog

Stores raw logs exactly as received from devices.

```sql
AttendanceLog
(
    Id,
    DeviceSN,
    UserId,
    VerifyMode,
    InOutMode,
    PunchTime,
    CreatedDate
)
```

---

## DailyAttendance

Stores processed daily attendance.

```sql
DailyAttendance
(
    Id,
    EmployeeId,
    AttendanceDate,
    CheckInTime,
    CheckOutTime,
    WorkingMinutes,
    Status
)
```

---

## DeviceCommand

Stores commands queued for devices.

```sql
DeviceCommand
(
    Id,
    DeviceSN,
    CommandText,
    Status,
    CreatedDate,
    ExecutedDate
)
```

---

## DeviceCommandResult

Stores command execution responses.

```sql
DeviceCommandResult
(
    Id,
    CommandId,
    DeviceSN,
    ResultText,
    CreatedDate
)
```

---

# Background Services

## DeviceHeartbeatWorker

Responsibilities:

* Detect inactive devices
* Mark devices offline
* Update online status

---

## AttendanceSyncWorker

Responsibilities:

* Process raw attendance logs
* Create daily attendance records
* Update check-in/check-out times

---

# Multi-Device Support

The system supports multiple attendance devices simultaneously.

Example:

```text
Device A (SN: K40A001)
Device B (SN: K40A002)
Device C (SN: K40A003)
```

Each device:

* Maintains separate command queues
* Sends independent attendance logs
* Has individual online status tracking

---

# Deployment

## Requirements

* Windows Server
* .NET 6 Runtime
* SQL Server 2012+
* IIS or Nginx
* Public Domain

---

## Build

```bash
dotnet restore
dotnet build
```

---

## Publish

```bash
dotnet publish -c Release
```

Published files will be available under:

```text
/bin/Release/net6.0/publish
```

---

# HTTPS Deployment with Reverse Proxy

Many older ZKTeco devices only communicate over HTTP. So a reverse proxy using Nginx or Windows IIS is required for communicating over HTTPS.

Recommended setup:

```text
K40 Device
     |
 HTTP
     |
     v

Nginx Reverse Proxy
     |
 HTTPS
     |
     v

ASP.NET Core API
```

Benefits:

* Supports legacy HTTP devices
* Maintains HTTPS security externally
* Simplifies certificate management

---

# Logging

The system logs:

* Device registration
* Heartbeats
* Attendance uploads
* Command execution
* Errors and exceptions

---

# Limitations

### K40 Device Restrictions

The device:

* Only works for 'HTTP' and does not work for 'HTTPS' connection
* Does not support JSON responses
* Uses predefined endpoints only
* Requires plain text responses
* Accepts only device-specific command formats

Example response:

```text
OK
```

or

```text
C:1234:DATA UPDATE USERINFO
```

---

# Future Enhancements

* User synchronization
* Employee template synchronization
* Face data synchronization
* Fingerprint synchronization
* Real-time attendance dashboard
* SignalR live monitoring
* Device health monitoring

---

# License

This project is intended for attendance management systems using multiple ZKTeco attendance devices.

---

# Author

Developed for ZKTeco K40 Attendance Integration using ASP.NET Core 6 Web API and SQL Server 2012.
