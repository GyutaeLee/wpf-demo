FUNCTION_BLOCK RoomTemperature
VAR_INPUT
    RoomTempC : INT;
    Enabled : BOOL;
END_VAR
VAR_OUTPUT
    Warning : BOOL;
END_VAR

IF Enabled AND (RoomTempC >= 30) THEN
    Warning := TRUE;
ELSE
    Warning := FALSE;
END_IF;
END_FUNCTION_BLOCK
