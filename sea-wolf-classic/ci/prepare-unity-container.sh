#!/usr/bin/env sh
set -eu

# Unity 6.6+ requires more than Docker's default 64 MiB of shared memory.
# GitLab's saas-linux-* runners allow this container-local remount.
minimum_shm_kib=1049600
available_shm_kib=$(df -Pk /dev/shm | awk 'NR == 2 { print $4 }')
if [ "$available_shm_kib" -lt "$minimum_shm_kib" ]; then
  echo "Increasing container shared memory to 2 GiB for Unity."
  if ! mount -o remount,size=2G /dev/shm; then
    echo "Configure the Docker runner with shm_size = 2147483648, then retry."
    exit 1
  fi
fi
available_shm_kib=$(df -Pk /dev/shm | awk 'NR == 2 { print $4 }')
if [ "$available_shm_kib" -lt "$minimum_shm_kib" ]; then
  echo "Unity needs at least 1025 MiB available in /dev/shm."
  exit 1
fi
df -h /dev/shm
